import { css, customElement, html, nothing, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UMB_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { CONTENT_CHECKS_SECTION_ALIAS } from "../section/constants.js";
import { CC_DOCUMENT_CHECKS_CONTEXT } from "./document-checks.context-token.js";
import type { CcDocumentChecksWorkspaceContext, CheckSummaryStatus } from "./document-checks.workspace-context.js";
import { cardStateOf, showsLastResults } from "./document-checks-card-state.js";
import type { RunProgress } from "./document-checks-run.js";
import { placeKey } from "./place-key.js";
import type { CheckSummary, CheckSummaryPlace } from "./document-checks-summary.types.js";
import { countPlaces } from "./summary-counts.js";
import type { CcSuggestFixRequest, CcUndoSuggestionRequest } from "./components/checks-row.element.js";
import { umbracoAiApplyTools, undoSuggestion, type SuggestionApplyTools } from "./suggestions/apply-suggestion.js";
import { openSuggestFixModal } from "./suggestions/open-suggest-fix-modal.js";
import { suggestFixModalData } from "./suggestions/suggest-fix-modal-data.js";
import "./components/checks-details.element.js";
import "./components/checks-foot.element.js";
import "./components/checks-ghost.element.js";
import "./components/checks-panel.element.js";
import "./components/checks-status-card.element.js";

/**
 * The Checks tab: a status card, and under it the last results (Must fix, Suggestions, the foot)
 * when there are some. What the card says comes from the check summary and the run the document checks
 * context owns (this view starts a run and observes it); the card's states are picked in `cardStateOf`.
 */
@customElement("cc-document-checks-workspace-view")
export class CcDocumentChecksWorkspaceViewElement extends UmbLitElement {
    @state()
    private _contentKey?: string;

    @state()
    private _culture?: string;

    /** The check summary the view is drawn from. Owned by the document checks context. */
    @state()
    private _summary?: CheckSummary;

    @state()
    private _summaryStatus: CheckSummaryStatus = "loading";

    @state()
    private _isRunning = false;

    @state()
    private _progress?: RunProgress;

    /** The open document has edits that aren't saved. */
    @state()
    private _hasUnsavedChanges = false;

    /** The open document has never been saved. */
    @state()
    private _isNew = false;

    /** The user has the Content Checks section, so they can open the technical details. */
    @state()
    private _canShowDetails = false;

    /** The places with a suggestion applied and not saved yet. Owned by the document checks context. */
    @state()
    private _applied: ReadonlyMap<string, unknown> = new Map();

    @state()
    private _detailsOpen = false;

    /** Ticks periodically so the "Checked X ago" label stays fresh without user interaction. */
    @state()
    private _now = Date.now();

    #clockTimer?: ReturnType<typeof setInterval>;
    #checksContext?: CcDocumentChecksWorkspaceContext;
    #documentContext?: typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;

    constructor() {
        super();
        this.consumeContext(UMB_ENTITY_CONTEXT, (context) => {
            this.observe(
                context?.unique,
                (unique) => {
                    this._contentKey = unique ?? undefined;
                },
                "_observeUnique",
            );
        });
        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#documentContext = context;
            // Edits and saves both change whether the open document differs from the saved one.
            const update = () => {
                this._hasUnsavedChanges = context?.getHasUnpersistedChanges() ?? false;
            };
            this.observe(context?.data, update, "_observeDocumentData");
            this.observe(context?.persistedData, update, "_observePersistedData");
            this.observe(
                context?.isNew,
                (isNew) => {
                    this._isNew = isNew ?? false;
                },
                "_observeIsNew",
            );
        });
        this.consumeContext(UMB_CURRENT_USER_CONTEXT, (context) => {
            this.observe(
                context?.currentUser,
                (user) => {
                    this._canShowDetails = user?.allowedSections?.includes(CONTENT_CHECKS_SECTION_ALIAS) ?? false;
                },
                "_observeCurrentUser",
            );
        });
        this.consumeContext(CC_DOCUMENT_CHECKS_CONTEXT, (context) => {
            this.#checksContext = context;
            this.observe(
                context?.summary,
                (summary) => {
                    this._summary = summary;
                    // "Checked 2 minutes ago" is measured from now, and now moves only every 30 seconds.
                    this._now = Date.now();
                },
                "_observeSummary",
            );
            this.observe(
                context?.culture,
                (culture) => {
                    this._culture = culture;
                },
                "_observeCulture",
            );
            this.observe(
                context?.isRunning,
                (isRunning) => {
                    this._isRunning = isRunning ?? false;
                },
                "_observeIsRunning",
            );
            this.observe(
                context?.progress,
                (progress) => {
                    this._progress = progress;
                },
                "_observeProgress",
            );
            this.observe(
                context?.applied,
                (applied) => {
                    this._applied = applied ?? new Map();
                },
                "_observeApplied",
            );
            this.observe(
                context?.status,
                (status) => {
                    this._summaryStatus = status ?? "loading";
                },
                "_observeSummaryStatus",
            );
        });
    }

    override connectedCallback() {
        super.connectedCallback();
        this.#clockTimer = setInterval(() => {
            this._now = Date.now();
        }, 30_000);
    }

    override disconnectedCallback() {
        super.disconnectedCallback();
        clearInterval(this.#clockTimer);
    }

    #onRun() {
        void this.#checksContext?.startRun();
    }

    #onTryAgain() {
        void this.#checksContext?.refresh();
    }

    #onSuggestFix(event: CustomEvent<CcSuggestFixRequest>) {
        const { item } = event.detail;
        const level = this._summary?.mustFix.includes(item)
            ? "danger"
            : this._summary?.suggestions.includes(item)
              ? "warning"
              : undefined;
        void this.#openSuggestFix(event.detail, level);
    }

    async #openSuggestFix(request: CcSuggestFixRequest, level?: "danger" | "warning") {
        const chosen = await openSuggestFixModal(this, request, level);
        // The modal placed the value; the Checks context remembers it so the row can show Applied and Undo.
        if (chosen) this.#checksContext?.markApplied(request.place, chosen.previousValue, chosen.appliedValue);
    }

    /** Umbraco.AI's tools for putting a value back. Replaceable so a spec can stand in for them. */
    applyTools: SuggestionApplyTools = umbracoAiApplyTools;

    /** Places whose Undo is running, so a second click doesn't write twice. */
    #undoing = new Set<string>();

    async #onUndoSuggestion(event: CustomEvent<CcUndoSuggestionRequest>) {
        const { item, place } = event.detail;
        const applied = this.#checksContext?.getApplied(place);
        const key = placeKey(place);
        if (!applied || this.#undoing.has(key)) return;
        this.#undoing.add(key);
        const result = await undoSuggestion(
            this,
            {
                place,
                previousValue: applied.previousValue,
                appliedValue: applied.appliedValue,
                fieldName: suggestFixModalData(item, place).fieldName,
            },
            this.applyTools,
        ).finally(() => this.#undoing.delete(key));
        if (result.undone) {
            this.#checksContext?.clearApplied(place);
            return;
        }
        // The editor cancelled the "Replace your changes?" question: the field and the Undo button stay.
        if (result.reason === "cancelled") return;
        const notifications = await this.getContext(UMB_NOTIFICATION_CONTEXT);
        notifications?.peek("danger", {
            data: { headline: this.localize.term("contentChecksSuggest_undoFailed"), message: result.message },
        });
    }

    #onToggleDetails() {
        this._detailsOpen = !this._detailsOpen;
    }

    #getPropertyValue = (alias: string) => this.#documentContext?.getPropertyValue(alias);

    // Only a summary that says no hides the button; while it's loading or failed, nothing is claimed.
    get _canRun() {
        return this._summary?.canRun !== false;
    }

    override render() {
        const summary = this._summary;
        const cardState = cardStateOf({
            status: this._summaryStatus,
            summary,
            isRunning: this._isRunning,
            isNew: this._isNew,
        });
        if (cardState === "loading") return html`<uui-loader-bar></uui-loader-bar>`;

        const isApplied = (place: CheckSummaryPlace) => this._applied.has(placeKey(place));
        const lastResults = summary && showsLastResults(cardState, summary) ? summary : undefined;
        // All passed is the card alone, except an admin also gets the passed line to open details from.
        const passedOnly = cardState === "allPassed" && this._canShowDetails ? summary : undefined;
        const foot = lastResults ?? passedOnly;

        return html`
            <div class="checked" @cc-suggest-fix=${this.#onSuggestFix} @cc-undo-suggestion=${this.#onUndoSuggestion}>
                <cc-checks-status-card
                    .state=${cardState}
                    .mustFixCount=${summary ? countPlaces(summary.mustFix) : 0}
                    .suggestionCount=${summary?.suggestions.length ?? 0}
                    .totalCount=${summary?.totalCount ?? 0}
                    .checkedAtUtc=${summary?.checkedAtUtc}
                    .now=${this._now}
                    .progress=${this._progress}
                    .appliedCount=${this._applied.size}
                    ?hasUnsavedChanges=${this._hasUnsavedChanges}
                    .canRun=${this._canRun}
                    @check-again=${this.#onRun}
                    @try-again=${this.#onTryAgain}></cc-checks-status-card>
                ${
                    cardState === "unsaved" || cardState === "never"
                        ? html`<cc-checks-ghost></cc-checks-ghost>`
                        : nothing
                }
                ${
                    lastResults
                        ? html`
                              ${
                                  lastResults.mustFix.length > 0
                                      ? html`<cc-checks-panel
                                            heading="Must fix"
                                            tone="danger"
                                            .items=${lastResults.mustFix}
                                            .openScope=${this._contentKey ?? ""}
                                            .getPropertyValue=${this.#getPropertyValue}
                                            .isApplied=${isApplied}></cc-checks-panel>`
                                      : nothing
                              }
                              ${
                                  lastResults.suggestions.length > 0
                                      ? html`<cc-checks-panel
                                            heading="Suggestions"
                                            tone="warning"
                                            .items=${lastResults.suggestions}
                                            .openScope=${this._contentKey ?? ""}
                                            .getPropertyValue=${this.#getPropertyValue}
                                            .isApplied=${isApplied}></cc-checks-panel>`
                                      : nothing
                              }
                          `
                        : nothing
                }
                ${
                    foot
                        ? html`<cc-checks-foot
                                  .passedCount=${foot.passedCount}
                                  .notEvaluatedCount=${foot.notEvaluatedCount}
                                  .skippedCount=${foot.skippedCount}
                                  .skippedMandatoryCount=${foot.skippedMandatoryCount}
                                  ?blocksPublishFromSkipped=${foot.blocksPublishFromSkipped}
                                  ?blocksPublishFromNotEvaluated=${foot.blocksPublishFromNotEvaluated}
                                  ?allPassed=${cardState === "allPassed"}
                                  ?canShowDetails=${this._canShowDetails}
                                  ?detailsOpen=${this._detailsOpen}
                                  ?isRunning=${this._isRunning}
                                  .canRun=${this._canRun}
                                  @toggle-details=${this.#onToggleDetails}
                                  @check-again=${this.#onRun}></cc-checks-foot>
                              ${
                                  this._canShowDetails && this._detailsOpen
                                      ? html`<cc-checks-details
                                            .contentKey=${this._contentKey ?? ""}
                                            .culture=${this._culture}
                                            .checkedAtUtc=${foot.checkedAtUtc}></cc-checks-details>`
                                      : nothing
                              }`
                        : nothing
                }
            </div>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
                padding: var(--uui-size-layout-1);
            }
            .checked {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-layout-1);
            }
        `,
    ];
}

export default CcDocumentChecksWorkspaceViewElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-document-checks-workspace-view": CcDocumentChecksWorkspaceViewElement;
    }
}
