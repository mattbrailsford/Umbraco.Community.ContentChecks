import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { CheckSummaryItem } from "../document-checks-summary.types.js";
import "./block-label.element.js";

/**
 * One to-do row: what to do, and where underneath it. Text only: no buttons, and no way to open
 * the places of a merged row yet (it just says how many there are).
 */
@customElement("cc-checks-row")
export class CcChecksRowElement extends UmbLitElement {
    @property({ attribute: false })
    item?: CheckSummaryItem;

    /** Reads a property's current value from the open document, for block names. */
    @property({ attribute: false })
    getPropertyValue?: (alias: string) => unknown;

    /**
     * `where` is the tab (when the field is on one), then for each block step the block property's
     * name and the block's name, then the field's name for a top-level field. A single place knows
     * which entries are blocks, so those are drawn by the block label; a merged row's `where` is
     * only the part its places share, so it stays plain text.
     */
    #renderWhere(item: CheckSummaryItem) {
        const place = item.places.length === 1 ? item.places[0] : undefined;
        const firstStepIndex = place?.tabAlias ? 1 : 0;

        return item.where.map((name, index) => {
            const step = place ? (index - firstStepIndex - 1) / 2 : -1;
            const isBlock = place && Number.isInteger(step) && step >= 0 && step < place.path.length;
            return html`${index > 0 ? html` › ` : nothing}${
                isBlock
                    ? html`<cc-block-label
                          .steps=${place.path.slice(0, step + 1)}
                          .getPropertyValue=${this.getPropertyValue}></cc-block-label>`
                    : name
            }`;
        });
    }

    override render() {
        const item = this.item;
        if (!item) return nothing;

        return html`
            <div class="row">
                <div>
                    <div class="instruction">${item.instruction}</div>
                    <div class="meta">${item.isWholePage ? "Whole page" : this.#renderWhere(item)}</div>
                </div>
                ${item.places.length > 1 ? html`<span class="meta">${item.places.length} places</span>` : nothing}
            </div>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            .row {
                display: grid;
                grid-template-columns: minmax(0, 1fr) auto;
                align-items: center;
                gap: var(--uui-size-space-5);
                padding: var(--uui-size-space-4) var(--uui-size-space-5);
            }
            .meta {
                color: var(--uui-color-text-alt);
                font-size: var(--uui-type-small-size);
            }
        `,
    ];
}

export default CcChecksRowElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-row": CcChecksRowElement;
    }
}
