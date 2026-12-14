import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { plural } from "../summary-counts.js";

/** The box at the foot of the Checks view: what passed, and what couldn't be checked. */
@customElement("cc-checks-foot")
export class CcChecksFootElement extends UmbLitElement {
    @property({ type: Number })
    passedCount = 0;

    @property({ type: Number })
    notEvaluatedCount = 0;

    @property({ type: Boolean })
    blocksPublish = false;

    override render() {
        if (this.passedCount === 0 && this.notEvaluatedCount === 0) return nothing;

        return html`
            <uui-box>
                ${
                    this.passedCount > 0
                        ? html`<div class="line">
                              <span class="dot positive"></span>
                              <span
                                  >${this.passedCount} other ${plural(this.passedCount, "check looks", "checks look")}
                                  good</span
                              >
                          </div>`
                        : nothing
                }
                ${
                    this.notEvaluatedCount > 0
                        ? html`<div class="line">
                              <span class="dot none"></span>
                              <span
                                  >${this.notEvaluatedCount} couldn't be checked right
                                  now.${
                                      this.blocksPublish ? " Publishing is blocked until this can be checked." : nothing
                                  }</span
                              >
                          </div>`
                        : nothing
                }
            </uui-box>
        `;
    }

    static override styles = css`
        uui-box {
            --uui-box-default-padding: 0;
        }
        .line {
            display: flex;
            align-items: center;
            gap: var(--uui-size-space-3);
            padding: var(--uui-size-space-4) var(--uui-size-space-5);
        }
        .line + .line {
            border-top: 1px solid var(--uui-color-divider);
        }
        .dot {
            flex: none;
            width: 10px;
            height: 10px;
            border-radius: 50%;
            box-sizing: border-box;
        }
        .dot.positive {
            background: var(--uui-color-positive);
        }
        .dot.none {
            border: 2px solid var(--uui-color-border-emphasis);
        }
    `;
}

export default CcChecksFootElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-foot": CcChecksFootElement;
    }
}
