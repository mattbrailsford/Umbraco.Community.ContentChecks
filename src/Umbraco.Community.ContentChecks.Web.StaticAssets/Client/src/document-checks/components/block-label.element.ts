import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbUfmResolvedEvent } from "@umbraco-cms/backoffice/ufm";
import type { CheckSummaryStep } from "../document-checks-summary.types.js";
import { isUsableBlockLabel } from "./block-label-text.js";
import { resolveBlockValues } from "./block-label-values.js";

/**
 * A block's name, the way the block editor shows it: the block type's label template rendered by
 * `umb-ufm-render` with the block's current values from the open document. The server's
 * fallback name shows until the label has rendered, and stays if it never does (no template, or
 * the block is gone from the open document) or if what rendered isn't a usable name (see
 * `isUsableBlockLabel`).
 */
@customElement("cc-block-label")
export class CcBlockLabelElement extends UmbLitElement {
    /** The path from the document to this block; the last step is the block itself. */
    @property({ attribute: false })
    steps: CheckSummaryStep[] = [];

    /** Reads a property's current value from the open document; the block's values come from it. */
    @property({ attribute: false })
    getPropertyValue?: (alias: string) => unknown;

    @state()
    private _rendered = false;

    #onResolved(event: UmbUfmResolvedEvent) {
        this._rendered = isUsableBlockLabel(event.detail.text);
    }

    override render() {
        const block = this.steps[this.steps.length - 1];
        if (!block) return nothing;
        const template = block.labelTemplate;
        const values = this.getPropertyValue ? resolveBlockValues(this.getPropertyValue, this.steps) : undefined;

        return html`
            ${this._rendered ? nothing : html`<span>${block.fallbackLabel}</span>`}
            ${
                template && values
                    ? html`<umb-ufm-render
                          inline
                          ?hidden=${!this._rendered}
                          .markdown=${template}
                          .value=${values}
                          @umb-ufm-resolved=${this.#onResolved}></umb-ufm-render>`
                    : nothing
            }
        `;
    }

    static override styles = css`
        :host {
            font-weight: 700;
        }
        [hidden] {
            display: none;
        }
    `;
}

export default CcBlockLabelElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-block-label": CcBlockLabelElement;
    }
}
