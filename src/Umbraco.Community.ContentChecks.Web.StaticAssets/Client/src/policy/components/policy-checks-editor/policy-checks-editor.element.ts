import { css, customElement, html, property, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import { UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { UmbSorterController } from "@umbraco-cms/backoffice/sorter";
import { CheckTypesService } from "../../../api/sdk.gen.js";
import type { CheckTypeResponseModel } from "../../../api/types.gen.js";
import type { ContentChecksPolicyCheckModel } from "../../types.js";
import { CONTENT_CHECKS_CHECK_TYPE_PICKER_MODAL } from "../../modals/check-type-picker/check-type-picker-modal.token.js";
import { CONTENT_CHECKS_CHECK_CONFIG_EDITOR_MODAL } from "../../modals/check-config-editor/check-config-editor-modal.token.js";

const elementName = "cc-policy-checks-editor";

/**
 * Editable list of a policy's checks -- a ref-node list where adding opens a type-picker modal
 * (which check type to run) followed by a config modal (requirement level/failure-policy plus the check type's own
 * schema-driven fields); editing an existing check reopens the config modal directly.
 *
 * @fires change - Fired (as UmbChangeEvent) when the check list changes; read `.checks` off the target.
 */
@customElement(elementName)
export class CcPolicyChecksEditorElement extends UmbLitElement {
    @property({ type: Array })
    public get checks(): ContentChecksPolicyCheckModel[] {
        return this._checks;
    }
    public set checks(value: ContentChecksPolicyCheckModel[]) {
        this.#setChecks(value ?? []);
    }

    @state()
    private _checks: ContentChecksPolicyCheckModel[] = [];

    @state()
    private _checkTypes: CheckTypeResponseModel[] = [];

    #sorter = new UmbSorterController<ContentChecksPolicyCheckModel>(this, {
        getUniqueOfElement: (element) => element.id,
        getUniqueOfModel: (check) => check.key,
        identifier: "ContentChecks.SorterIdentifier.PolicyChecks",
        itemSelector: "uui-ref-node",
        containerSelector: "uui-ref-list",
        onChange: ({ model }) => {
            this.#setChecks(model);
            this.#emitChange();
        },
    });

    #setChecks(checks: ContentChecksPolicyCheckModel[]) {
        this._checks = checks;
        this.#sorter.setModel(checks);
    }

    override connectedCallback() {
        super.connectedCallback();
        this.#loadCheckTypes();
    }

    async #loadCheckTypes() {
        const { data } = await tryExecute(this, CheckTypesService.getCheckTypes());
        this._checkTypes = data ?? [];
    }

    #checkTypeFor(checkTypeAlias: string): CheckTypeResponseModel | undefined {
        return this._checkTypes.find((c) => c.alias === checkTypeAlias);
    }

    #emitChange() {
        this.dispatchEvent(new UmbChangeEvent());
    }

    async #onAdd() {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const pickerModal = modalManager.open(this, CONTENT_CHECKS_CHECK_TYPE_PICKER_MODAL, {
            data: { checkTypes: this._checkTypes },
        });

        const result = await pickerModal.onSubmit();
        if (!result?.check) return;

        this.#setChecks([...this._checks, result.check]);
        this.#emitChange();
    }

    async #onEdit(check: ContentChecksPolicyCheckModel, index: number) {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const checkType = this.#checkTypeFor(check.checkTypeAlias);
        if (!checkType) return;

        const configModal = modalManager.open(this, CONTENT_CHECKS_CHECK_CONFIG_EDITOR_MODAL, {
            data: { checkType, existingCheck: check },
        });

        try {
            const result = await configModal.onSubmit();
            if (!result?.check) return;

            this.#setChecks(this._checks.map((r, i) => (i === index ? result.check : r)));
            this.#emitChange();
        } catch {
            // Modal was cancelled -- do nothing.
        }
    }

    #onRemove(index: number) {
        this.#setChecks(this._checks.filter((_, i) => i !== index));
        this.#emitChange();
    }

    #summaryFor(check: ContentChecksPolicyCheckModel): string {
        const notEvaluatedLabel = check.notEvaluatedPolicy === "FailOpen" ? "fail open" : "fail closed";
        return `${check.requirementLevel} · If not evaluated: ${notEvaluatedLabel}`;
    }

    override render() {
        return html`
            <uui-ref-list>
                ${repeat(
                    this._checks,
                    (_check, index) => index,
                    (check, index) => this.#renderCheck(check, index),
                )}
            </uui-ref-list>
            <uui-button id="btn-add" label="Add check" look="placeholder" @click=${this.#onAdd}></uui-button>
        `;
    }

    #renderCheck(check: ContentChecksPolicyCheckModel, index: number) {
        const checkType = this.#checkTypeFor(check.checkTypeAlias);
        return html`
            <uui-ref-node
                id=${check.key}
                name=${check.name || checkType?.name || check.checkTypeAlias}
                detail=${this.#summaryFor(check)}
                @open=${() => this.#onEdit(check, index)}
            >
                <umb-icon slot="icon" name="icon-checkbox"></umb-icon>
                <uui-action-bar slot="actions">
                    <uui-button label="Edit" @click=${() => this.#onEdit(check, index)}>
                        <uui-icon name="icon-edit"></uui-icon>
                    </uui-button>
                    <uui-button
                        label="Remove"
                        @click=${(e: Event) => {
                            e.stopPropagation();
                            this.#onRemove(index);
                        }}
                    >
                        <uui-icon name="icon-trash"></uui-icon>
                    </uui-button>
                </uui-action-bar>
            </uui-ref-node>
        `;
    }

    static override styles = [
        css`
            uui-ref-node {
                padding-top: calc(var(--uui-size-2, 6px) + 5px);
                padding-bottom: calc(var(--uui-size-2, 6px) + 5px);
            }
            uui-ref-node::before {
                border-top: 1px solid var(--uui-color-divider-standalone);
            }
            #btn-add {
                width: 100%;
                margin-top: var(--uui-size-space-4);
            }
        `,
    ];
}

export default CcPolicyChecksEditorElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: CcPolicyChecksEditorElement;
    }
}
