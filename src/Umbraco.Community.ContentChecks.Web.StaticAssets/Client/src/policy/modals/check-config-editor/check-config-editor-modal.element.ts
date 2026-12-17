import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import type {
    ContentChecksCheckConfigEditorModalData,
    ContentChecksCheckConfigEditorModalValue,
} from "./check-config-editor-modal.token.js";
import type { ContentChecksPolicyCheckModel } from "../../types.js";
import "../../../core/components/model-editor/model-editor.element.js";

const elementName = "content-checks-check-config-editor-modal";

@customElement(elementName)
export class ContentChecksCheckConfigEditorModalElement extends UmbModalBaseElement<
    ContentChecksCheckConfigEditorModalData,
    ContentChecksCheckConfigEditorModalValue
> {
    @state()
    private _name = "";

    @state()
    private _requirementLevel: ContentChecksPolicyCheckModel["requirementLevel"] = "Recommended";

    @state()
    private _notEvaluatedPolicy: ContentChecksPolicyCheckModel["notEvaluatedPolicy"] = "FailOpen";

    @state()
    private _configModel: Record<string, unknown> = {};

    override connectedCallback() {
        super.connectedCallback();

        if (this.data?.existingCheck) {
            this._name = this.data.existingCheck.name ?? "";
            this._requirementLevel = this.data.existingCheck.requirementLevel;
            this._notEvaluatedPolicy = this.data.existingCheck.notEvaluatedPolicy;
            this._configModel = this.data.existingCheck.config ? { ...this.data.existingCheck.config } : {};
        }
    }

    #onNameChange(e: Event) {
        this._name = (e.target as HTMLInputElement).value;
    }

    #onRequirementLevelChange(e: Event) {
        this._requirementLevel = (e.target as HTMLSelectElement)
            .value as ContentChecksPolicyCheckModel["requirementLevel"];
    }

    #onNotEvaluatedPolicyChange(e: Event) {
        this._notEvaluatedPolicy = (e.target as HTMLSelectElement)
            .value as ContentChecksPolicyCheckModel["notEvaluatedPolicy"];
    }

    #onConfigChange(e: CustomEvent<{ model: Record<string, unknown> }>) {
        this._configModel = e.detail.model;
    }

    #onSubmit() {
        const check: ContentChecksPolicyCheckModel = {
            // Preserve an existing check's identity across an edit -- crypto.randomUUID() only for
            // a genuinely new check, so results already stored against it stay matched.
            key: this.data?.existingCheck?.key ?? crypto.randomUUID(),
            checkTypeAlias: this.data!.checkType.alias,
            name: this._name.trim() || null,
            requirementLevel: this._requirementLevel,
            notEvaluatedPolicy: this._notEvaluatedPolicy,
            config: Object.keys(this._configModel).length > 0 ? this._configModel : null,
        };

        this.value = { check };
        this.modalContext?.submit();
    }

    #onCancel() {
        this.modalContext?.reject();
    }

    override render() {
        const isEditing = !!this.data?.existingCheck;
        const checkType = this.data?.checkType;
        const headline = isEditing ? `Edit ${checkType?.name ?? "Check"}` : `Configure ${checkType?.name ?? "Check"}`;

        return html`
            <umb-body-layout headline=${headline}>
                <div>
                    <uui-box headline="General">
                        <umb-property-layout
                            orientation="vertical"
                            label="Name"
                            description='An optional display title for this check, e.g. "Meta description required". Falls back to the check type&apos;s name when left blank.'>
                            <div slot="editor">
                                <uui-input
                                    id="name"
                                    placeholder=${checkType?.name ?? "Enter a name..."}
                                    .value=${this._name}
                                    @input=${this.#onNameChange}></uui-input>
                            </div>
                        </umb-property-layout>

                        <umb-property-layout
                            orientation="vertical"
                            label="Requirement level"
                            description="How important a failing check is. Whether it actually blocks anything is decided separately, by a Guard.">
                            <div slot="editor">
                                <uui-select
                                    id="requirement-level"
                                    .value=${this._requirementLevel}
                                    .options=${[
                                        {
                                            value: "Optional",
                                            name: "Optional",
                                            selected: this._requirementLevel === "Optional",
                                        },
                                        {
                                            value: "Recommended",
                                            name: "Recommended",
                                            selected: this._requirementLevel === "Recommended",
                                        },
                                        {
                                            value: "Mandatory",
                                            name: "Mandatory",
                                            selected: this._requirementLevel === "Mandatory",
                                        },
                                    ]}
                                    @change=${this.#onRequirementLevelChange}>
                                </uui-select>
                            </div>
                        </umb-property-layout>

                        <umb-property-layout
                            orientation="vertical"
                            label="If not evaluated"
                            description="How to treat this check if it could not be evaluated.">
                            <div slot="editor">
                                <uui-select
                                    id="notEvaluatedPolicy"
                                    .value=${this._notEvaluatedPolicy}
                                    .options=${[
                                        {
                                            value: "FailOpen",
                                            name: "Fail open (don't block)",
                                            selected: this._notEvaluatedPolicy === "FailOpen",
                                        },
                                        {
                                            value: "FailClosed",
                                            name: "Fail closed (treat as failed)",
                                            selected: this._notEvaluatedPolicy === "FailClosed",
                                        },
                                    ]}
                                    @change=${this.#onNotEvaluatedPolicyChange}>
                                </uui-select>
                            </div>
                        </umb-property-layout>
                    </uui-box>

                    <cc-model-editor
                        .schema=${checkType?.configSchema}
                        .model=${this._configModel}
                        @change=${this.#onConfigChange}
                        empty-message="This check takes no configuration."
                        default-group-label="Config"
                        style="margin-top: var(--uui-size-layout-1);">
                    </cc-model-editor>
                </div>
                <div slot="actions">
                    <uui-button label="Cancel" @click=${this.#onCancel}>Cancel</uui-button>
                    <uui-button
                        look="primary"
                        color="positive"
                        label=${isEditing ? "Save" : "Add"}
                        @click=${this.#onSubmit}>
                        ${isEditing ? "Save" : "Add"}
                    </uui-button>
                </div>
            </umb-body-layout>
        `;
    }

    static override styles = [
        css`
            uui-box {
                --uui-box-default-padding: 0 var(--uui-size-space-5);
            }
            uui-box:not(:first-child) {
                margin-top: var(--uui-size-layout-1);
            }
            uui-select,
            uui-input#name {
                width: 100%;
            }
        `,
    ];
}

export { ContentChecksCheckConfigEditorModalElement as element };

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: ContentChecksCheckConfigEditorModalElement;
    }
}
