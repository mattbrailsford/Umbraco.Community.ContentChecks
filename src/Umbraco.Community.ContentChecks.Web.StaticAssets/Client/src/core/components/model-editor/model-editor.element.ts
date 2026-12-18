import { css, customElement, html, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { UmbPropertyValueData, UmbPropertyDatasetElement } from "@umbraco-cms/backoffice/property";
import type { CheckConfigFieldResponseModel, CheckConfigSchemaResponseModel } from "../../../api/types.gen.js";

/**
 * Event detail for model editor value changes.
 */
export interface ContentChecksModelEditorChangeEventDetail {
    model: Record<string, unknown>;
}

// A field key is a dotted path into the model ("criteria.alt-length.min"). The property dataset
// keys values by alias, so each key travels as a dot-free alias ("criteria__alt-length__min").
const toAlias = (key: string) => key.replace(/\./g, "__");

function getByPath(model: Record<string, unknown> | undefined, key: string): unknown {
    let current: unknown = model;
    for (const part of key.split(".")) {
        if (current === null || typeof current !== "object") return undefined;
        current = (current as Record<string, unknown>)[part];
    }
    return current;
}

function setByPath(target: Record<string, unknown>, key: string, value: unknown) {
    const parts = key.split(".");
    const last = parts.pop()!;
    let current = target;
    for (const part of parts) {
        const next = current[part];
        if (next === null || typeof next !== "object") {
            current[part] = {};
        }
        current = current[part] as Record<string, unknown>;
    }
    current[last] = value;
}

function isDeepEqual(a: unknown, b: unknown): boolean {
    if (a === b) return true;
    if (a === null || b === null || typeof a !== "object" || typeof b !== "object") return false;
    if (Array.isArray(a) !== Array.isArray(b)) return false;
    const aKeys = Object.keys(a);
    if (aKeys.length !== Object.keys(b).length) return false;
    return aKeys.every(
        (key) => key in b && isDeepEqual((a as Record<string, unknown>)[key], (b as Record<string, unknown>)[key]),
    );
}

/**
 * Reusable model editor component that renders a dynamic form based on a check's config schema.
 * Uses Umbraco's own property dataset and property elements for rendering fields -- no bespoke
 * form per check type.
 *
 * @fires change - Fired when field values change
 */
@customElement("cc-model-editor")
export class CcModelEditorElement extends UmbLitElement {
    @property({ type: Object })
    schema?: CheckConfigSchemaResponseModel;

    @property({ type: Object })
    model?: Record<string, unknown>;

    @property({ type: String, attribute: "empty-message" })
    emptyMessage?: string;

    /** Heading for the box holding fields that don't declare their own `group`. */
    @property({ type: String, attribute: "default-group-label" })
    defaultGroupLabel = "General";

    @state()
    private _propertyValues: UmbPropertyValueData[] = [];

    /** The values as they stand now, so a field's `visibleWhen` follows edits live. Hidden fields keep theirs. */
    @state()
    private _currentModel: Record<string, unknown> = {};

    #isInitialized = false;
    #lastEmittedModel: Record<string, unknown> | null = null;

    override shouldUpdate(changedProperties: Map<string, unknown>): boolean {
        if (this.#isInitialized && changedProperties.size === 1 && changedProperties.has("model")) {
            if (this.#isModelEchoUpdate(this.model)) {
                return false;
            }
            this.#isInitialized = false;
        }
        return true;
    }

    override updated(changedProperties: Map<string, unknown>) {
        if (changedProperties.has("schema")) {
            this.#isInitialized = false;
            this.#lastEmittedModel = null;
        }

        if (!this.#isInitialized && this.schema) {
            this.#populatePropertyValues();
            this.#isInitialized = true;
        }
    }

    #populatePropertyValues() {
        if (!this.schema) {
            this._propertyValues = [];
            return;
        }
        this._propertyValues = this.schema.fields.map((field) => ({
            alias: toAlias(field.key),
            value: getByPath(this.model, field.key) ?? field.defaultValue,
        }));

        const populatedModel = this.#toModel(this._propertyValues);
        this._currentModel = populatedModel;
        if (!this.#isModelEqual(this.model, populatedModel)) {
            this.#lastEmittedModel = populatedModel;
            this.updateComplete.then(() => {
                this.dispatchEvent(
                    new CustomEvent<ContentChecksModelEditorChangeEventDetail>("change", {
                        detail: { model: populatedModel },
                        bubbles: true,
                        composed: true,
                    }),
                );
            });
        }
    }

    #isModelEchoUpdate(incomingModel: Record<string, unknown> | undefined): boolean {
        if (!this.#lastEmittedModel || !incomingModel) {
            return false;
        }
        return this.#isModelEqual(incomingModel, this.#lastEmittedModel);
    }

    #isModelEqual(a: Record<string, unknown> | undefined, b: Record<string, unknown>): boolean {
        return !!a && isDeepEqual(a, b);
    }

    /** Builds the nested model from dataset values, mapping each alias back to its field key. */
    #toModel(values: UmbPropertyValueData[]): Record<string, unknown> {
        const keysByAlias = new Map((this.schema?.fields ?? []).map((field) => [toAlias(field.key), field.key]));
        const model: Record<string, unknown> = {};
        for (const { alias, value } of values) {
            setByPath(model, keysByAlias.get(alias) ?? alias, value);
        }
        return model;
    }

    #onChange(e: Event) {
        const dataset = e.target as UmbPropertyDatasetElement;
        const model = this.#toModel(dataset.value);

        this.#lastEmittedModel = model;
        this._currentModel = model;
        // Keep the dataset's seed in step with its live values: the re-render a visibility change
        // causes hands the seed back to the dataset, which would otherwise reset every field.
        this._propertyValues = dataset.value;

        this.dispatchEvent(
            new CustomEvent<ContentChecksModelEditorChangeEventDetail>("change", {
                detail: { model },
                bubbles: true,
                composed: true,
            }),
        );
    }

    #propertyConfigCache = new Map<string, { source: unknown; value: Array<{ alias: string; value: unknown }> }>();

    #toPropertyConfig(field: CheckConfigFieldResponseModel): Array<{ alias: string; value: unknown }> {
        const cached = this.#propertyConfigCache.get(field.key);
        if (cached && cached.source === field.editorConfig) return cached.value;

        const value = this.#convertPropertyConfig(field.editorConfig);
        this.#propertyConfigCache.set(field.key, { source: field.editorConfig, value });

        return value;
    }

    #convertPropertyConfig(config: unknown): Array<{ alias: string; value: unknown }> {
        if (!config) return [];
        if (Array.isArray(config)) return config as Array<{ alias: string; value: unknown }>;
        if (typeof config !== "object") return [];
        return Object.entries(config).map(([alias, value]) => ({ alias, value }));
    }

    #groupFields(fields: CheckConfigFieldResponseModel[]): Array<[string, CheckConfigFieldResponseModel[]]> {
        const generalKey = this.defaultGroupLabel;
        const groups = new Map<string, CheckConfigFieldResponseModel[]>();
        groups.set(generalKey, []);

        for (const field of fields) {
            const key = field.group ?? generalKey;
            if (!groups.has(key)) {
                groups.set(key, []);
            }
            groups.get(key)!.push(field);
        }

        if (groups.get(generalKey)!.length === 0) {
            groups.delete(generalKey);
        }

        for (const groupFields of groups.values()) {
            // sortOrder is typed number | string by the generated client (the API's own int
            // schema is deliberately lenient about numeric-string input) -- coerce for comparison.
            groupFields.sort((a, b) => Number(a.sortOrder) - Number(b.sortOrder));
        }

        return Array.from(groups.entries());
    }

    /** A field with no condition always shows; otherwise only while the controlling field holds one of the listed values. */
    #isVisible(field: CheckConfigFieldResponseModel): boolean {
        const condition = field.visibleWhen;
        if (!condition) return true;
        const current = getByPath(this._currentModel, condition.key);
        // A dropdown can hold its single choice as a one-item list.
        const held = Array.isArray(current) ? current : [current];
        return held.some((value) => condition.values.some((expected) => isDeepEqual(expected, value)));
    }

    // Always stacked (labelOnTop), so every field lines up whatever the width.
    #renderField(field: CheckConfigFieldResponseModel) {
        return html`
            <umb-property
                label=${field.label}
                description=${field.description ?? ""}
                alias=${toAlias(field.key)}
                property-editor-ui-alias=${field.editorUiAlias ?? "Umb.PropertyEditorUi.TextBox"}
                .config=${this.#toPropertyConfig(field)}
                .appearance=${{ labelOnTop: true }}
                .validation=${{ mandatory: field.isRequired }}>
            </umb-property>
        `;
    }

    override render() {
        if (!this.schema) {
            return html`<uui-loader-bar></uui-loader-bar>`;
        }

        if (this.schema.fields.length === 0) {
            return html`<p class="placeholder-text">${this.emptyMessage ?? "No configurable fields."}</p>`;
        }

        return html`
            <umb-property-dataset .value=${this._propertyValues} @change=${this.#onChange}>
                ${
                    // Keyed, so a field keeps its element when a linked field appears above it (else its toggle replays its animation).
                    repeat(
                        this.#groupFields(this.schema.fields.filter((f) => this.#isVisible(f))),
                        ([groupKey]) => groupKey,
                        ([groupKey, fields]) =>
                            html`<uui-box headline=${this.localize.string(groupKey)}
                                >${repeat(
                                    fields,
                                    (f) => f.key,
                                    (f) => this.#renderField(f),
                                )}</uui-box
                            >`,
                    )
                }
            </umb-property-dataset>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
            }
            .placeholder-text {
                margin: 0;
                padding: var(--uui-size-space-5) 0;
                color: var(--uui-color-text-alt);
                font-style: italic;
            }
            uui-box {
                --uui-box-default-padding: 0 var(--uui-size-space-5);
                margin-top: var(--uui-size-layout-1);
            }
            uui-box:first-child {
                margin-top: 0;
            }
        `,
    ];
}

export default CcModelEditorElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-model-editor": CcModelEditorElement;
    }
}
