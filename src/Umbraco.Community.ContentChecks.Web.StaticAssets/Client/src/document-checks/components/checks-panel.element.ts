import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
import "./checks-row.element.js";

/** A box of rows under a coloured dot heading ("Must fix", "Suggestions"). Draws nothing when empty. */
@customElement("cc-checks-panel")
export class CcChecksPanelElement extends UmbLitElement {
    @property()
    heading = "";

    @property()
    tone: "danger" | "warning" = "danger";

    @property({ attribute: false })
    items: CheckSummaryItem[] = [];

    /** Reads a property's current value from the open document, for block names. */
    @property({ attribute: false })
    getPropertyValue?: (alias: string) => unknown;

    /** Whether a suggestion was applied to a place and not saved yet. */
    @property({ attribute: false })
    isApplied?: (place: CheckSummaryPlace) => boolean;

    /** What the rows remember their open state under: the document they belong to. */
    @property()
    openScope = "";

    override render() {
        if (this.items.length === 0) return nothing;

        return html`
            <uui-box>
                <div slot="headline"><span class="dot ${this.tone}"></span>${this.heading}</div>
                ${this.items.map((item) => html`<cc-checks-row .item=${item} .openScope=${this.openScope} .getPropertyValue=${this.getPropertyValue} .isApplied=${this.isApplied}></cc-checks-row>`)}
            </uui-box>
        `;
    }

    static override styles = css`
        uui-box {
            --uui-box-default-padding: 0;
        }
        cc-checks-row + cc-checks-row {
            display: block;
            border-top: 1px solid var(--uui-color-divider);
        }
        .dot {
            display: inline-block;
            width: 10px;
            height: 10px;
            border-radius: 50%;
            margin-right: var(--uui-size-space-3);
        }
        .dot.danger {
            background: var(--uui-color-danger);
        }
        .dot.warning {
            background: var(--uui-color-warning);
        }
    `;
}

export default CcChecksPanelElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-panel": CcChecksPanelElement;
    }
}
