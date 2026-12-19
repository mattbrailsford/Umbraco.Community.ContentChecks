import { css, customElement, html, nothing, state, unsafeHTML } from "@umbraco-cms/backoffice/external/lit";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UmbModalBaseElement } from "@umbraco-cms/backoffice/modal";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { sanitizeHTML } from "@umbraco-cms/backoffice/utils";
import { applySuggestion, umbracoAiApplyTools, type SuggestionApplyTools } from "./apply-suggestion.js";
import type { CcSuggestFixModalData, CcSuggestFixModalValue } from "./suggest-fix.modal-token.js";
import { isEmptyValue, isRichText, sameValue, topVariantOf, valueAt } from "./suggest-fix-value.js";
import {
    CcSuggestionRepository,
    type SuggestFixError,
    type SuggestFixFailureCategory,
    type SuggestFixOutcome,
    type SuggestFixSource,
} from "./suggestion.repository.js";

type DocumentContext = typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;

/** Where the request is: in flight, answered, or failed (with whether Try again makes sense). */
type ModalState =
    { kind: "loading" } | { kind: "answered"; outcome: SuggestFixOutcome } | { kind: "failed"; error: SuggestFixError };

/** Statuses that say this field can't have a suggestion, however many times it is asked. */
const unavailableStatuses = [400, 403, 404, 409];

/**
 * The Suggest a fix modal. Asks the server for one suggestion as soon as it opens, from the open
 * page's current value of the field's top-level property, and shows it beside the current value and
 * what it fixes. Closing it cancels a request still in flight.
 */
@customElement("cc-suggest-fix-modal")
export class CcSuggestFixModalElement extends UmbModalBaseElement<CcSuggestFixModalData, CcSuggestFixModalValue> {
    /** Where requests go. Replaceable so a spec can decide each answer. */
    repository: SuggestFixSource = new CcSuggestionRepository(this);

    /** Umbraco.AI's tools for placing and staging the value. Replaceable so a spec can stand in for them. */
    applyTools: SuggestionApplyTools = umbracoAiApplyTools;

    /** Why Apply didn't apply: the adapter's refusal, shown under Suggested. */
    @state()
    private _applyError?: string;

    @state()
    private _applying = false;

    @state()
    private _state: ModalState = { kind: "loading" };

    /** The field's value in the open page, read when the request was sent. */
    @state()
    private _current: unknown;

    /** The top-level value differs from the saved page's. */
    @state()
    private _unsaved = false;

    #documentContext?: DocumentContext;
    #started = false;
    #request?: AbortController;
    #earlierSuggestions: string[] = [];

    constructor() {
        super();
        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#documentContext = context;
            if (context && !this.#started) {
                this.#started = true;
                void this.#send();
            }
        });
    }

    override connectedCallback() {
        super.connectedCallback();
        void this.#loadNotice();
    }

    override disconnectedCallback() {
        super.disconnectedCallback();
        this.#request?.abort();
    }

    /** Umbraco.AI's notice element: loaded only now, so a site without Umbraco.AI never loads it. */
    async #loadNotice() {
        try {
            await import(/* @vite-ignore */ noticeModule);
        } catch (error) {
            console.warn("Content Checks: the AI notice could not be loaded.", error);
        }
    }

    async #send() {
        const data = this.data;
        const context = this.#documentContext;
        if (!data || !context) return;

        this.#request?.abort();
        const request = new AbortController();
        this.#request = request;
        this._state = { kind: "loading" };
        this._applyError = undefined;

        const { place } = data;
        const topAlias = place.path[0]?.propertyAlias ?? place.propertyAlias;
        const variantId = await topVariantOf(context, place);
        if (request.signal.aborted) return;
        const rootValue = context.getPropertyValue(topAlias, variantId);
        const saved = context
            .getPersistedData()
            ?.values?.find(
                (value) =>
                    value.alias === topAlias &&
                    (value.culture ?? null) === variantId.culture &&
                    (value.segment ?? null) === variantId.segment,
            );
        this._current = valueAt(rootValue, place.path, place.propertyAlias);
        // Only this field's value counts: other edits to the page, or the same block list, don't.
        this._unsaved =
            context.getPersistedData() !== undefined &&
            !sameValue(this._current, valueAt(saved?.value, place.path, place.propertyAlias));

        const contentKey = context.getUnique();
        if (!contentKey) {
            this._state = { kind: "failed", error: { status: 404 } };
            return;
        }

        const result = await this.repository.suggest(
            {
                contentKey,
                culture: place.culture ?? null,
                segment: place.segment ?? null,
                propertyAlias: place.propertyAlias,
                path: place.path.map((step) => ({ propertyAlias: step.propertyAlias, elementKey: step.elementKey })),
                rootValue,
                earlierSuggestions: [...this.#earlierSuggestions],
            },
            request.signal,
        );
        // A closed or replaced request has nothing to show.
        if (request.signal.aborted) return;
        this._state = result.data
            ? { kind: "answered", outcome: result.data }
            : { kind: "failed", error: result.error ?? { status: 0 } };
    }

    #close() {
        this.#request?.abort();
        this._rejectModal();
    }

    #tryAnother() {
        if (this._state.kind === "answered" && this._state.outcome.displayValue) {
            this.#earlierSuggestions.push(this._state.outcome.displayValue);
        }
        void this.#send();
    }

    async #apply() {
        const data = this.data;
        const state = this._state;
        if (this._applying || !data || state.kind !== "answered") return;
        this._applying = true;
        this._applyError = undefined;
        try {
            const result = await applySuggestion(
                this,
                {
                    place: data.place,
                    value: state.outcome.value,
                    basedOn: state.outcome.basedOn,
                    fieldName: data.fieldName,
                },
                this.applyTools,
            );
            if (result.applied) {
                this.modalContext?.setValue({
                    suggestion: state.outcome,
                    previousValue: result.previousValue,
                    appliedValue: result.appliedValue,
                });
                this.modalContext?.submit();
            } else if (result.reason === "refused") {
                this._applyError = result.message;
            }
        } finally {
            this._applying = false;
        }
    }

    get #heading() {
        const data = this.data;
        if (!data) return "";
        return [...data.where, ...data.place.path.map((step) => step.fallbackLabel), data.fieldName].join(" › ");
    }

    #renderValue(value: unknown, display: string | null | undefined, className: string) {
        const rich = isRichText(value);
        const empty = rich ? isEmptyValue(value) : isEmptyValue(display ?? value);
        return html`<div class="value ${className}">
            ${
                empty
                    ? html`<span class="empty">${this.localize.term("contentChecksLabels_empty")}</span>`
                    : rich
                      ? unsafeHTML(sanitizeHTML(display ?? value.markup))
                      : (display ?? String(value))
            }
        </div>`;
    }

    #failureReason(category?: SuggestFixFailureCategory) {
        return this.localize.term(`contentChecksSuggest_failure${category ?? "Unknown"}`);
    }

    #statusLine(icon: string, text: string, className = "") {
        return html`<div class="status ${className}"><uui-icon name=${icon}></uui-icon> ${text}</div>`;
    }

    /** What the Suggested row says when there is no suggestion to show. */
    #renderNoSuggestion(state: Exclude<ModalState, { kind: "loading" }>) {
        if (state.kind === "failed") {
            const { status, retryAfterSeconds, category } = state.error;
            if (status === 429) {
                return this.#statusLine(
                    "icon-alert",
                    this.localize.term("contentChecksSuggest_rateLimited", retryAfterSeconds),
                    "error",
                );
            }
            if (unavailableStatuses.includes(status)) {
                return this.#statusLine("icon-info", this.localize.term("contentChecksSuggest_unavailable"));
            }
            return this.#statusLine(
                "icon-alert",
                this.localize.term("contentChecksSuggest_failed", status === 502 ? this.#failureReason(category) : ""),
                "error",
            );
        }
        const { outcome } = state;
        switch (outcome.status) {
            case "Declined":
                return this.#statusLine(
                    "icon-info",
                    this.localize.term("contentChecksSuggest_declined", outcome.reason ?? ""),
                );
            case "NoPassingValue":
                return this.#statusLine("icon-info", this.localize.term("contentChecksSuggest_noPassingValue"));
            case "NothingToFix":
                return this.#statusLine("icon-info", this.localize.term("contentChecksSuggest_nothingToFix"));
            default:
                // Nothing waits for Save: the field varies by language and none was given to check it in.
                if (outcome.notReChecked.length === 0) {
                    return this.#statusLine(
                        "icon-info",
                        this.localize.term("contentChecksSuggest_notCheckableWithoutLanguage"),
                    );
                }
                return this.#statusLine(
                    "icon-info",
                    this.localize.term("contentChecksSuggest_checkedAfterSave", outcome.notReChecked.join(", ")),
                );
        }
    }

    #renderChecked(outcome: SuggestFixOutcome) {
        if (outcome.fixed.length + outcome.stillOpen.length + outcome.notReChecked.length === 0) return nothing;
        return html`<div class="property">
            <uui-label>${this.localize.term("contentChecksLabels_checked")}</uui-label>
            <div class="outcome">
                ${outcome.fixed.map(
                    (text) =>
                        html`<div class="ok">
                            <uui-icon name="icon-check"></uui-icon>
                            ${this.localize.term("contentChecksSuggest_fixes", text)}
                        </div>`,
                )}
                ${outcome.stillOpen.map(
                    (text) =>
                        html`<div class="left">
                            <uui-icon name="icon-alert"></uui-icon>
                            ${this.localize.term("contentChecksSuggest_stillToFix", text)}
                        </div>`,
                )}
                ${outcome.notReChecked.map(
                    (text) =>
                        html`<div>
                            <uui-icon name="icon-info"></uui-icon>
                            ${this.localize.term("contentChecksSuggest_checkedAfterSave", text)}
                        </div>`,
                )}
            </div>
        </div>`;
    }

    #renderSuggested() {
        const state = this._state;
        if (state.kind === "loading") {
            return html`<div class="status">
                <uui-loader-circle></uui-loader-circle> ${this.localize.term("contentChecksSuggest_writing")}
            </div>`;
        }
        if (state.kind === "answered" && state.outcome.status === "Suggested") {
            return html`${this.#renderValue(state.outcome.value, state.outcome.displayValue, "new")}
            ${this._applyError ? this.#statusLine("icon-alert", this._applyError, "error apply-error") : nothing}`;
        }
        return this.#renderNoSuggestion(state);
    }

    #renderButtons() {
        const state = this._state;
        const suggested = state.kind === "answered" && state.outcome.status === "Suggested";
        const retry =
            (state.kind === "answered" && state.outcome.status === "NoPassingValue") ||
            (state.kind === "failed" &&
                state.error.status !== 429 &&
                !unavailableStatuses.includes(state.error.status));
        return html`
            <uui-button slot="actions" label=${this.localize.term("general_close")} @click=${this.#close}>
                ${this.localize.term("general_close")}
            </uui-button>
            ${
                retry
                    ? html`<uui-button
                          slot="actions"
                          look="secondary"
                          label=${this.localize.term("contentChecksActions_tryAgain")}
                          @click=${this.#tryAnother}>
                          ${this.localize.term("contentChecksActions_tryAgain")}
                      </uui-button>`
                    : nothing
            }
            ${
                suggested
                    ? html`<uui-button
                          slot="actions"
                          look="secondary"
                          label=${this.localize.term("contentChecksActions_tryAnother")}
                          @click=${this.#tryAnother}>
                          ${this.localize.term("contentChecksActions_tryAnother")}
                      </uui-button>`
                    : nothing
            }
            ${
                suggested || state.kind === "loading"
                    ? html`<uui-button
                          slot="actions"
                          look="primary"
                          color="positive"
                          label=${this.localize.term("contentChecksActions_apply")}
                          ?disabled=${!suggested || this._applying}
                          state=${this._applying ? "waiting" : nothing}
                          @click=${this.#apply}>
                          ${this.localize.term("contentChecksActions_apply")}
                      </uui-button>`
                    : nothing
            }
        `;
    }

    override render() {
        const state = this._state;
        const instruction = this.data?.instruction;
        const showNotice = state.kind === "answered" && state.outcome.status === "Suggested";
        return html`
            <umb-body-layout headline=${this.localize.term("contentChecksActions_suggestAFix")}>
                <uui-box headline=${this.#heading}>
                    ${
                        instruction
                            ? html`<div class="property">
                                  <uui-label>${this.localize.term("contentChecksLabels_toFix")}</uui-label>
                                  <div class="fixline">
                                      <span class="dot ${this.data?.level ?? ""}"></span>${instruction}
                                  </div>
                              </div>`
                            : nothing
                    }
                    <div class="property">
                        <uui-label>
                            ${this.localize.term(
                                this._unsaved ? "contentChecksLabels_currentNotSaved" : "contentChecksLabels_current",
                            )}
                        </uui-label>
                        ${this.#renderValue(this._current, undefined, "old")}
                    </div>
                    <div class="property">
                        <uui-label>${this.localize.term("contentChecksLabels_suggested")}</uui-label>
                        <div>${this.#renderSuggested()}</div>
                    </div>
                    ${state.kind === "answered" && state.outcome.status === "Suggested" ? this.#renderChecked(state.outcome) : nothing}
                </uui-box>
                ${
                    showNotice
                        ? html`<uai-disclosure-notice class="notice" location="content-checks"></uai-disclosure-notice>`
                        : nothing
                }
                ${this.#renderButtons()}
            </umb-body-layout>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                position: relative;
            }
            .property {
                display: grid;
                grid-template-columns: minmax(0, 1fr) minmax(0, 2fr);
                gap: var(--uui-size-space-4);
                padding: var(--uui-size-space-4) 0;
                border-top: 1px solid var(--uui-color-divider-standalone);
            }
            .property:first-child {
                border-top: none;
            }
            .fixline {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-3);
            }
            .dot.danger {
                background: var(--uui-color-danger);
            }
            .dot.warning {
                background: var(--uui-color-warning);
            }
            .dot {
                flex: none;
                width: 8px;
                height: 8px;
                border-radius: 50%;
                background: var(--uui-color-border-emphasis);
            }
            .value {
                padding: var(--uui-size-space-3) var(--uui-size-space-4);
                border: 1px solid var(--uui-color-border);
                border-radius: var(--uui-border-radius);
                background: var(--uui-color-surface);
                overflow-wrap: anywhere;
            }
            .value.old {
                color: var(--uui-color-text-alt);
                background: var(--uui-color-surface-alt);
            }
            .value.new {
                border-color: var(--uui-color-selected);
            }
            .value p {
                margin: 0 0 var(--uui-size-space-3);
            }
            .value p:last-child {
                margin-bottom: 0;
            }
            .empty {
                font-style: italic;
            }
            .status {
                display: flex;
                align-items: flex-start;
                gap: var(--uui-size-space-3);
            }
            .status uui-icon,
            .status uui-loader-circle {
                flex: none;
            }
            .apply-error {
                margin-top: var(--uui-size-space-3);
            }
            .status.error {
                color: var(--uui-color-danger-standalone);
            }
            .outcome {
                display: grid;
                gap: var(--uui-size-space-2);
            }
            .outcome > div {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-2);
            }
            .ok {
                color: var(--uui-color-positive-standalone);
            }
            .left {
                color: var(--uui-color-warning-standalone);
            }
            .notice {
                display: block;
                margin-top: var(--uui-size-space-4);
                color: var(--uui-color-text-alt);
                font-size: var(--uui-type-small-size);
            }
        `,
    ];
}

/** Umbraco.AI's package, which defines `uai-disclosure-notice`. */
const noticeModule = "@umbraco-ai/core";

export default CcSuggestFixModalElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-suggest-fix-modal": CcSuggestFixModalElement;
    }
}
