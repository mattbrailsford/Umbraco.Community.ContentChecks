import { css, customElement, html, nothing, property } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { formatRelativeTime } from "../format-relative-time.js";
import type { CheckCardState } from "../document-checks-card-state.js";
import type { RunProgress } from "../document-checks-run.js";
import { plural } from "../summary-counts.js";

const UNSAVED_NOTE = "Checks run on the last saved version. Save to include your latest changes.";

interface CardContent {
    mark: "danger" | "positive" | "ring" | "ring-danger" | "ring-positive" | "loading" | "alert";
    headline: string;
    meta: string;
    button?: { label: string; look: "primary" | "secondary"; event: "check-again" | "try-again"; disabled?: boolean };
}

/**
 * The card at the top of the Checks view. In the Checked state it says how many things to fix before
 * publishing (the must-fix count is places; the suggestion count is rows); the other states say
 * what is going on instead (never checked, checking, changed since, all passed, no checks, couldn't load).
 */
@customElement("cc-checks-status-card")
export class CcChecksStatusCardElement extends UmbLitElement {
    @property()
    state: Exclude<CheckCardState, "loading"> = "checked";

    @property({ type: Number })
    mustFixCount = 0;

    /** The number of suggestion rows (not places), as the list under the card shows them. */
    @property({ type: Number })
    suggestionCount = 0;

    /** How many checks the last run covered, for "All 67 checks passed". */
    @property({ type: Number })
    totalCount = 0;

    @property()
    checkedAtUtc?: string;

    /** Milliseconds since the epoch; changes so "checked 2 minutes ago" stays fresh. */
    @property({ type: Number })
    now = Date.now();

    /** The run's progress while checking; the count is left out until the first one arrives. */
    @property({ attribute: false })
    progress?: RunProgress;

    /** The open document has edits that aren't saved; checks only see the saved version. */
    @property({ type: Boolean })
    hasUnsavedChanges = false;

    /** How many places have a suggestion applied and not saved yet. The counts above still describe the saved page. */
    @property({ type: Number })
    appliedCount = 0;

    /** The user may start a run. Without it (no Update on the page) there is no Check now / Check again button. */
    @property({ type: Boolean })
    canRun = true;

    #fire(name: "check-again" | "try-again") {
        this.dispatchEvent(new CustomEvent(name, { bubbles: true, composed: true }));
    }

    #checkedMeta() {
        const parts: string[] = [];
        if (this.state === "allPassed") {
            parts.push(`All ${this.totalCount} ${plural(this.totalCount, "check")} passed.`);
        } else if (this.mustFixCount > 0) {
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

    #content(): CardContent {
        const fixedLastTime = this.mustFixCount > 0;
        switch (this.state) {
            case "never":
                return {
                    mark: "ring",
                    headline: "Not checked yet",
                    meta: "Check this page to see what to fix before you publish.",
                    button: { label: "Check now", look: "primary", event: "check-again" },
                };
            case "unsaved":
                return {
                    mark: "ring",
                    headline: "Save this page to check it",
                    meta: "Once it's saved, we'll check it and list anything to fix here, with where to find it.",
                };
            case "noChecks":
                return {
                    mark: "ring",
                    headline: "No checks for this page",
                    meta: "Nothing is set up to check this type of page.",
                };
            case "checking": {
                const count = this.progress ? `${this.progress.done} of ${this.progress.total} done. ` : "";
                return {
                    mark: "loading",
                    headline: "Checking the page",
                    meta: `${count}You can keep working, we'll update this when it's finished.`,
                    button: { label: "Check again", look: "secondary", event: "check-again", disabled: true },
                };
            }
            case "changed":
                return {
                    mark: fixedLastTime ? "ring-danger" : "ring-positive",
                    headline: fixedLastTime
                        ? `${this.mustFixCount} ${plural(this.mustFixCount, "thing")} to fix last time`
                        : "Passed last time",
                    meta: `You've changed the page since then. Check again ${fixedLastTime ? "to see what's left" : "to be sure"}.`,
                    button: { label: "Check again", look: "primary", event: "check-again" },
                };
            case "failed":
                return {
                    mark: "alert",
                    headline: "We couldn't load the checks",
                    meta: "Something went wrong on our side. Try again in a moment.",
                    button: { label: "Try again", look: "secondary", event: "try-again" },
                };
            case "allPassed":
                return {
                    mark: "positive",
                    headline: "Ready to publish",
                    meta: this.#checkedMeta(),
                    button: { label: "Check again", look: "secondary", event: "check-again" },
                };
            default:
                return {
                    mark: fixedLastTime ? "danger" : "positive",
                    headline: fixedLastTime
                        ? `Fix ${this.mustFixCount} ${plural(this.mustFixCount, "thing")} before you publish`
                        : "No must-fix problems",
                    meta: this.#checkedMeta(),
                    button: { label: "Check again", look: "secondary", event: "check-again" },
                };
        }
    }

    #renderMark(mark: CardContent["mark"]) {
        switch (mark) {
            case "danger":
                return html`<div class="mark danger">${this.mustFixCount}</div>`;
            case "ring-danger":
                return html`<div class="mark ring danger">${this.mustFixCount}</div>`;
            case "positive":
                return html`<div class="mark positive"><uui-icon name="icon-check"></uui-icon></div>`;
            case "ring-positive":
                return html`<div class="mark ring positive"></div>`;
            case "loading":
                return html`<div class="mark ring"><uui-loader-circle></uui-loader-circle></div>`;
            case "alert":
                return html`<div class="mark ring"><uui-icon name="icon-alert"></uui-icon></div>`;
            default:
                return html`<div class="mark ring"></div>`;
        }
    }

    override render() {
        const content = this.#content();
        // The unsaved note takes the place of the line under the headline where that line is about the
        // checked results; in the other states it is added to the end.
        const replacesMeta = ["checked", "allPassed", "never"].includes(this.state);
        const showNote =
            this.hasUnsavedChanges && this.state !== "failed" && this.state !== "noChecks" && this.state !== "unsaved";
        const meta = showNote
            ? [replacesMeta ? undefined : content.meta, UNSAVED_NOTE].filter(Boolean).join(" ")
            : content.meta;
        // Try again re-reads the checks, so it stays; starting a run needs Update on the page.
        const button = content.button?.event === "check-again" && !this.canRun ? undefined : content.button;

        return html`
            <uui-box>
                <div class="status">
                    ${this.#renderMark(content.mark)}
                    <div class="text">
                        <div class="headline">
                            ${content.headline}
                            ${
                                this.appliedCount > 0
                                    ? html`<span class="pending" data-mark="applied-pending"
                                          >${this.localize.term("contentChecksLabels_appliedPending", this.appliedCount)}</span
                                      >`
                                    : nothing
                            }
                        </div>
                        <div class="meta">${meta}</div>
                    </div>
                    ${
                        button
                            ? html`<uui-button
                                  look=${button.look}
                                  label=${button.label}
                                  ?disabled=${button.disabled}
                                  @click=${() => this.#fire(button.event)}>
                                  ${button.label}
                              </uui-button>`
                            : nothing
                    }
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
        .mark.ring {
            background: none;
            border: 3px solid var(--uui-color-border-emphasis);
            color: var(--uui-color-text-alt);
        }
        .mark.ring.positive {
            border-color: var(--uui-color-positive);
        }
        .mark.ring.danger {
            border-color: var(--uui-color-danger);
            color: var(--uui-color-danger);
        }
        uui-button[disabled] {
            opacity: 0.5;
            cursor: not-allowed;
        }
        .text {
            flex-grow: 1;
        }
        .headline {
            font-weight: 700;
            font-size: var(--uui-type-h5-size);
            line-height: 1.3;
        }
        .pending {
            margin-left: var(--uui-size-space-2);
            font-weight: 400;
            font-size: var(--uui-type-small-size);
            color: var(--uui-color-positive-standalone);
            white-space: nowrap;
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
