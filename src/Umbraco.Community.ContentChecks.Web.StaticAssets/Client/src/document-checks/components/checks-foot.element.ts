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

    /** Checks skipped because a blocking check failed; they run once the must-fix items are fixed. */
    @property({ type: Number })
    skippedCount = 0;

    /** How many of the skipped checks are must-fix. */
    @property({ type: Number })
    skippedMandatoryCount = 0;

    /** Publishing is blocked because checks were skipped: the note sits on the skipped line. */
    @property({ type: Boolean })
    blocksPublishFromSkipped = false;

    /** Publishing is blocked because checks couldn't be evaluated: the note sits on the couldn't-be-checked line. */
    @property({ type: Boolean })
    blocksPublishFromNotEvaluated = false;

    /** Every check passed, so the line reads "N checks passed" rather than "N other checks look good". */
    @property({ type: Boolean })
    allPassed = false;

    /** The user has the Content Checks section, so the passed line carries Show details. */
    @property({ type: Boolean })
    canShowDetails = false;

    @property({ type: Boolean })
    detailsOpen = false;

    /** A run is in progress, so Try again waits like Check again does. */
    @property({ type: Boolean })
    isRunning = false;

    /** The user may start a run; without it there is no Try again button. */
    @property({ type: Boolean })
    canRun = true;

    #fire(name: "toggle-details" | "check-again") {
        this.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true }));
    }

    override render() {
        if (this.passedCount === 0 && this.notEvaluatedCount === 0 && this.skippedCount === 0 && !this.canShowDetails) {
            return nothing;
        }

        return html`
            <uui-box>
                ${
                    this.passedCount > 0 || this.canShowDetails
                        ? html`<div class="line">
                              ${
                                  this.passedCount > 0
                                      ? html`<span class="dot positive"></span>
                                            <span class="text">${this.#passedText()}</span>`
                                      : nothing
                              }
                              <span class="grow"></span>
                              ${
                                  this.canShowDetails
                                      ? html`<uui-button
                                            compact
                                            label=${this.detailsOpen ? "Hide details" : "Show details"}
                                            aria-expanded=${this.detailsOpen ? "true" : "false"}
                                            @click=${() => this.#fire("toggle-details")}></uui-button>`
                                      : nothing
                              }
                          </div>`
                        : nothing
                }
                ${
                    this.skippedCount > 0
                        ? html`<div class="line">
                              <span class="dot none"></span>
                              <span class="text">${this.#skippedText()}</span>
                          </div>`
                        : nothing
                }
                ${
                    this.notEvaluatedCount > 0
                        ? html`<div class="line">
                              <span class="dot none"></span>
                              <span class="text"
                                  >${this.notEvaluatedCount} couldn't be checked right
                                  now.${
                                      this.blocksPublishFromNotEvaluated
                                          ? " Publishing is blocked until this can be checked."
                                          : nothing
                                  }</span
                              >
                              <span class="grow"></span>
                              ${
                                  this.canRun
                                      ? html`<uui-button
                                            compact
                                            label="Try again"
                                            ?disabled=${this.isRunning}
                                            @click=${() => this.#fire("check-again")}></uui-button>`
                                      : nothing
                              }
                          </div>`
                        : nothing
                }
            </uui-box>
        `;
    }

    #skippedText() {
        const total = this.skippedCount;
        const mustFix = Math.min(this.skippedMandatoryCount, total);
        const rest = "will run once the must-fix items are fixed.";
        const note = this.blocksPublishFromSkipped ? " Publishing is blocked until these can be checked." : "";
        if (mustFix === 0) {
            return `${total} more ${plural(total, "check will", "checks will")} run once the must-fix items are fixed.${note}`;
        }
        if (total === 1) {
            return `1 more must-fix check ${rest}${note}`;
        }
        return `${total} more checks, ${mustFix} of them must-fix, ${rest}${note}`;
    }

    #passedText() {
        return this.allPassed
            ? `${this.passedCount} ${plural(this.passedCount, "check")} passed`
            : `${this.passedCount} other ${plural(this.passedCount, "check looks", "checks look")} good`;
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
        .grow {
            flex: 1;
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
