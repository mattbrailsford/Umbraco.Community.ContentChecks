import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { formatRelativeTime } from "../format-relative-time.js";
import { plural } from "../summary-counts.js";

/**
 * The card at the top of the Checks view: how many things to fix before publishing, a line of
 * context, and the button to check again. The must-fix count is places; the suggestion count is rows.
 */
@customElement("cc-checks-status-card")
export class CcChecksStatusCardElement extends UmbLitElement {
    @property({ type: Number })
    mustFixCount = 0;

    /** The number of suggestion rows (not places), as the list under the card shows them. */
    @property({ type: Number })
    suggestionCount = 0;

    @property()
    checkedAtUtc?: string;

    /** Milliseconds since the epoch; changes so "checked 2 minutes ago" stays fresh. */
    @property({ type: Number })
    now = Date.now();

    @property({ type: Boolean })
    running = false;

    #onCheckAgain() {
        this.dispatchEvent(new CustomEvent("check-again", { bubbles: true, composed: true }));
    }

    #renderMeta() {
        const parts: string[] = [];
        if (this.mustFixCount > 0) {
            parts.push(
                this.suggestionCount > 0
                    ? `There ${this.suggestionCount === 1 ? "is also" : "are also"} ${this.suggestionCount} ${plural(this.suggestionCount, "suggestion")}. Everything else looks good.`
                    : "Everything else looks good.",
            );
        } else {
            parts.push(
                this.suggestionCount > 0
                    ? `${this.suggestionCount} ${plural(this.suggestionCount, "suggestion")} to look at. Everything else looks good.`
                    : "Everything looks good.",
            );
        }
        if (this.checkedAtUtc) parts.push(`Checked ${formatRelativeTime(this.checkedAtUtc, this.now)}.`);
        return parts.join(" ");
    }

    override render() {
        const mustFix = this.mustFixCount > 0;

        return html`
            <uui-box>
                <div class="status">
                    ${
                        mustFix
                            ? html`<div class="mark danger">${this.mustFixCount}</div>`
                            : html`<div class="mark positive"><uui-icon name="icon-check"></uui-icon></div>`
                    }
                    <div class="text">
                        <div class="headline">
                            ${
                                mustFix
                                    ? `Fix ${this.mustFixCount} ${plural(this.mustFixCount, "thing")} before you publish`
                                    : "No must-fix problems"
                            }
                        </div>
                        <div class="meta">${this.#renderMeta()}</div>
                    </div>
                    <uui-button
                        look="secondary"
                        label="Check again"
                        ?disabled=${this.running}
                        @click=${this.#onCheckAgain}>
                        ${this.running ? html`<uui-loader-circle></uui-loader-circle>` : nothing}Check again
                    </uui-button>
                </div>
            </uui-box>
        `;
    }

    static override styles = css`
        .status {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-5);
        }
        .mark {
            flex: none;
            width: 42px;
            height: 42px;
            border-radius: 50%;
            display: flex;
            align-items: center;
            justify-content: center;
            box-sizing: border-box;
            font-weight: 700;
            font-size: var(--uui-type-h5-size);
            color: var(--uui-color-surface);
        }
        .mark.danger {
            background: var(--uui-color-danger);
        }
        .mark.positive {
            background: var(--uui-color-positive);
        }
        .text {
            flex-grow: 1;
        }
        .headline {
            font-weight: 700;
            font-size: var(--uui-type-h5-size);
            line-height: 1.3;
        }
        .meta {
            color: var(--uui-color-text-alt);
            font-size: var(--uui-type-small-size);
        }
    `;
}

export default CcChecksStatusCardElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-status-card": CcChecksStatusCardElement;
    }
}
