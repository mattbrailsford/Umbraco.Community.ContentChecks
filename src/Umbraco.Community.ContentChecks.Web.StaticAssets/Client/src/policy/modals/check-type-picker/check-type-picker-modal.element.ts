import { css, customElement, html, repeat, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbModalBaseElement, UMB_MODAL_MANAGER_CONTEXT } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { CheckTypeResponseModel } from "../../../api/types.gen.js";
import type {
    ContentChecksCheckTypePickerModalData,
    ContentChecksCheckTypePickerModalValue,
} from "./check-type-picker-modal.token.js";
import { CONTENT_CHECKS_CHECK_CONFIG_EDITOR_MODAL } from "../check-config-editor/check-config-editor-modal.token.js";

const elementName = "content-checks-check-type-picker-modal";

@customElement(elementName)
export class ContentChecksCheckTypePickerModalElement extends UmbModalBaseElement<
    ContentChecksCheckTypePickerModalData,
    ContentChecksCheckTypePickerModalValue
> {
    @state()
    private _checkTypes: CheckTypeResponseModel[] = [];

    override connectedCallback() {
        super.connectedCallback();
        this._checkTypes = this.data?.checkTypes ?? [];
    }

    async #handleSelect(checkType: CheckTypeResponseModel) {
        const modalManager = await this.getContext(UMB_MODAL_MANAGER_CONTEXT);
        if (!modalManager) return;

        const configModal = modalManager.open(this, CONTENT_CHECKS_CHECK_CONFIG_EDITOR_MODAL, {
            data: { checkType, existingCheck: undefined },
        });

        try {
            const configResult = await configModal.onSubmit();
            if (configResult?.check) {
                this.modalContext?.setValue({ checkType, check: configResult.check });
                this.modalContext?.submit();
            }
        } catch {
            // Config modal was cancelled -- stay on the picker.
        }
    }

    override render() {
        return html`
            <umb-body-layout headline=${this.data?.headline ?? "Select check type"}>
                <div id="main">
                    <uui-box>
                        <uui-ref-list>
                            ${repeat(
                                this._checkTypes,
                                (type) => type.alias,
                                (type) => this.#renderCheckType(type),
                            )}
                        </uui-ref-list>
                    </uui-box>
                </div>
                <uui-button slot="actions" label=${this.localize.term("general_close")} @click=${this._rejectModal}>
                    ${this.localize.term("general_close")}
                </uui-button>
            </umb-body-layout>
        `;
    }

    #renderCheckType(type: CheckTypeResponseModel) {
        return html`
            <uui-ref-node name=${type.name} detail=${type.description ?? ""} @open=${() => this.#handleSelect(type)}>
                <umb-icon slot="icon" name="icon-checkbox"></umb-icon>
            </uui-ref-node>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                position: relative;
            }

            #main {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-space-5);
            }

            uui-ref-node {
                padding-top: calc(var(--uui-size-2, 6px) + 5px);
                padding-bottom: calc(var(--uui-size-2, 6px) + 5px);
            }

            uui-ref-node::before {
                border-top: 1px solid var(--uui-color-divider-standalone);
            }
        `,
    ];
}

export { ContentChecksCheckTypePickerModalElement as element };

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: ContentChecksCheckTypePickerModalElement;
    }
}
