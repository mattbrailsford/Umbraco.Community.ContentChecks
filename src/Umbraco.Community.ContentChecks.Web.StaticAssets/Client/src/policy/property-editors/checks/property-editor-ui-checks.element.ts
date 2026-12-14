import { customElement, html, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbChangeEvent } from "@umbraco-cms/backoffice/event";
import type { UmbPropertyEditorUiElement } from "@umbraco-cms/backoffice/property-editor";
import type { ContentChecksPolicyCheckModel } from "../../types.js";
import type { CcPolicyChecksEditorElement } from "../../components/policy-checks-editor/policy-checks-editor.element.js";
import "../../components/policy-checks-editor/policy-checks-editor.element.js";

const elementName = "content-checks-property-editor-ui-checks";

/**
 * Property editor UI wrapping the checks editor, so a policy's checks are just another
 * `<umb-property>` in the same dataset as content type/start node -- getting property-layout
 * spacing and labeling for free instead of a bespoke box.
 */
@customElement(elementName)
export class ContentChecksPropertyEditorUiChecksElement extends UmbLitElement implements UmbPropertyEditorUiElement {
    @property({ type: Array })
    value: ContentChecksPolicyCheckModel[] = [];

    #onChange(e: Event) {
        const checksEditor = e.target as CcPolicyChecksEditorElement;
        this.value = checksEditor.checks;
        this.dispatchEvent(new UmbChangeEvent());
    }

    override render() {
        return html`<cc-policy-checks-editor
            .checks=${this.value ?? []}
            @change=${this.#onChange}></cc-policy-checks-editor>`;
    }
}

export default ContentChecksPropertyEditorUiChecksElement;

declare global {
    interface HTMLElementTagNameMap {
        [elementName]: ContentChecksPropertyEditorUiChecksElement;
    }
}
