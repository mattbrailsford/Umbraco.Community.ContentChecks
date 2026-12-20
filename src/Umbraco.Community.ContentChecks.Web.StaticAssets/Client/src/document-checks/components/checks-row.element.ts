import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
import "./block-label.element.js";
import { isRowOpen, setRowOpen } from "./open-rows.js";

/** Detail of the `cc-suggest-fix` event: the place the editor wants a suggestion for. */
export interface CcSuggestFixRequest {
    item: CheckSummaryItem;
    place: CheckSummaryPlace;
}

/** Detail of the `cc-undo-suggestion` event: the place whose applied suggestion the editor wants back. */
export type CcUndoSuggestionRequest = CcSuggestFixRequest;

/**
 * One to-do row: what to do, and where underneath it. A row with 2+ places opens in place to list
 * them (whole row clickable, Enter and Space work), and a row with guidance has a separate
 * "What's checked" toggle that shows the guidance inline.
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

    /** "... to "Can I cancel any time?"": the block's own label finishes an open instruction. */
    #renderBlockName(item: CheckSummaryItem) {
        const place = item.namesBlock && item.places.length === 1 ? item.places[0] : undefined;
        if (!place || place.path.length === 0) return nothing;
        return html` to “<cc-block-label
                .steps=${place.path}
                .getPropertyValue=${this.getPropertyValue}></cc-block-label
            >”`;
    }

    /** Whether a suggestion was applied to the place and not saved yet. The view answers from the Checks context. */
    @property({ attribute: false })
    isApplied?: (place: CheckSummaryPlace) => boolean;

    /** What open rows are remembered under, so a row key shared by two documents opens on neither. */
    @property({ attribute: false })
    openScope = "";

    @state()
    private _open = false;

    @state()
    private _showGuidance = false;

    #openKey?: string;

    #storeKey(item: CheckSummaryItem) {
        return `${this.openScope}|${item.key}`;
    }

    override willUpdate() {
        // Pick the stored open state up again when the row is drawn for a key it hasn't seen
        // (the view redraws its rows after Check again).
        if (this.item && this.#storeKey(this.item) !== this.#openKey) {
            this.#openKey = this.#storeKey(this.item);
            this._open = isRowOpen(this.#openKey);
            this._showGuidance = false;
        }
    }

    #toggleOpen() {
        if (!this.item) return;
        this._open = !this._open;
        setRowOpen(this.#storeKey(this.item), this._open);
    }

    #onSummaryKeydown(event: KeyboardEvent) {
        if (event.key !== "Enter" && event.key !== " ") return;
        event.preventDefault();
        this.#toggleOpen();
    }

    #toggleGuidance(event: Event) {
        event.stopPropagation();
        this._showGuidance = !this._showGuidance;
    }

    /** A place's name: its blocks one after another, or for a field on the page the field's name. */
    #renderPlaceName(item: CheckSummaryItem, place: CheckSummaryPlace) {
        if (place.path.length === 0) {
            const sharesField = item.places.every((p) => p.propertyAlias === place.propertyAlias);
            return html`<strong
                >${place.fieldName ?? (sharesField ? item.where[item.where.length - 1] : undefined) ?? place.propertyAlias}</strong
            >`;
        }
        return html`${place.path.map(
            (_, index) =>
                html`${index > 0 ? html` › ` : nothing}<cc-block-label
                        .steps=${place.path.slice(0, index + 1)}
                        .getPropertyValue=${this.getPropertyValue}></cc-block-label>`,
        )}`;
    }

    /** Tells the view this place wants a suggestion; the view opens the suggest modal (a later task). */
    #onSuggest(event: Event, item: CheckSummaryItem, place: CheckSummaryPlace) {
        event.stopPropagation();
        this.dispatchEvent(
            new CustomEvent<CcSuggestFixRequest>("cc-suggest-fix", {
                detail: { item, place },
                bubbles: true,
                composed: true,
            }),
        );
    }

    /** Tells the view the editor wants this place's applied suggestion taken back. */
    #onUndo(event: Event, item: CheckSummaryItem, place: CheckSummaryPlace) {
        event.stopPropagation();
        this.dispatchEvent(
            new CustomEvent<CcUndoSuggestionRequest>("cc-undo-suggestion", {
                detail: { item, place },
                bubbles: true,
                composed: true,
            }),
        );
    }

    #applied(place?: CheckSummaryPlace) {
        return place !== undefined && this.isApplied?.(place) === true;
    }

    /** The place's second line once a suggestion is applied: in the positive colour, until the page is saved. */
    #renderAppliedLine() {
        return html`<div class="meta applied">
            <uui-icon name="icon-check"></uui-icon> ${this.localize.term("contentChecksSuggest_applied")}
        </div>`;
    }

    #renderSuggestButton(item: CheckSummaryItem, place?: CheckSummaryPlace) {
        if (!place) return nothing;
        if (this.#applied(place)) {
            const undo = this.localize.term("contentChecksActions_undo");
            return html`<uui-button
                look="secondary"
                compact
                label=${undo}
                @click=${(event: Event) => this.#onUndo(event, item, place)}>
                <uui-icon name="icon-undo"></uui-icon> ${undo}
            </uui-button>`;
        }
        if (!place.canSuggest) return nothing;
        const label = this.localize.term("contentChecksActions_suggestAFix");
        return html`<uui-button
            look="secondary"
            compact
            label=${label}
            @click=${(event: Event) => this.#onSuggest(event, item, place)}>
            <uui-icon name="icon-wand"></uui-icon> ${label}
        </uui-button>`;
    }

    /** The item a place is about, as plain text (never markup), in the muted meta style. */
    #renderQuote(place?: CheckSummaryPlace) {
        return place?.quote ? html`<div class="meta quote">${place.quote}</div>` : nothing;
    }

    override render() {
        const item = this.item;
        if (!item) return nothing;
        const expandable = !item.isWholePage && item.places.length >= 2;
        const single = item.places.length === 1 ? item.places[0] : undefined;

        return html`
            <div class="row">
                <div
                    class="summary ${expandable ? "expandable" : ""}"
                    @click=${expandable ? this.#toggleOpen : nothing}
                    role=${expandable ? "button" : nothing}
                    tabindex=${expandable ? "0" : nothing}
                    aria-expanded=${expandable ? String(this._open) : nothing}
                    @keydown=${expandable ? this.#onSummaryKeydown : nothing}>
                    <div>
                        <div class="instruction">${item.instruction}${this.#renderBlockName(item)}</div>
                        ${this.#renderQuote(item.places.length === 1 ? item.places[0] : undefined)}
                        ${
                            this.#applied(single)
                                ? this.#renderAppliedLine()
                                : html`<div class="meta">
                                      ${item.isWholePage ? this.localize.term("contentChecksLabels_wholePage") : this.#renderWhere(item)}
                                  </div>`
                        }
                    </div>
                    ${expandable ? nothing : this.#renderSuggestButton(item, single)}
                    ${
                        expandable
                            ? html`<span class="meta toggle"
                                  >${this.localize.term("contentChecksLabels_places", item.places.length)}
                                  <uui-symbol-expand ?open=${this._open}></uui-symbol-expand
                              ></span>`
                            : nothing
                    }
                </div>
                ${
                    item.guidance
                        ? html`<button
                              type="button"
                              class="guidance-toggle"
                              aria-expanded=${String(this._showGuidance)}
                              @click=${this.#toggleGuidance}>
                              ${this.localize.term("contentChecksLabels_whatsChecked")}
                          </button>`
                        : nothing
                }
                ${item.guidance && this._showGuidance ? html`<div class="guidance meta">${item.guidance}</div>` : nothing}
                ${
                    expandable && this._open
                        ? html`<div class="places">
                              ${item.places.map(
                                  (place) =>
                                      html`<div class="place" data-mark="check-place">
                                          <div>
                                              <div>${this.#renderPlaceName(item, place)}</div>
                                              ${this.#renderQuote(place)}
                                              ${
                                                  this.#applied(place)
                                                      ? this.#renderAppliedLine()
                                                      : place.advice
                                                        ? html`<div class="meta">${place.advice}</div>`
                                                        : nothing
                                              }
                                          </div>
                                          ${this.#renderSuggestButton(item, place)}
                                      </div>`,
                              )}
                          </div>`
                        : nothing
                }
            </div>
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            .row {
                display: block;
                padding: var(--uui-size-space-4) var(--uui-size-space-5);
            }
            .summary {
                display: grid;
                grid-template-columns: minmax(0, 1fr) auto;
                align-items: center;
                gap: var(--uui-size-space-5);
            }
            .summary.expandable {
                cursor: pointer;
            }
            .toggle {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-2);
            }
            .meta {
                color: var(--uui-color-text-alt);
                font-size: var(--uui-type-small-size);
            }
            .applied {
                color: var(--uui-color-positive-standalone);
            }
            .quote {
                overflow-wrap: anywhere;
            }
            .guidance-toggle {
                all: unset;
                cursor: pointer;
                margin-top: var(--uui-size-space-2);
                color: var(--uui-color-interactive);
                font-size: var(--uui-type-small-size);
            }
            .guidance-toggle:hover {
                color: var(--uui-color-interactive-emphasis);
            }
            .guidance-toggle:focus-visible,
            .summary:focus-visible {
                outline: 2px solid var(--uui-color-focus);
                outline-offset: 2px;
            }
            .guidance {
                margin-top: var(--uui-size-space-2);
            }
            .place {
                display: grid;
                grid-template-columns: minmax(0, 1fr) auto;
                align-items: center;
                gap: var(--uui-size-space-5);
            }
            .places {
                margin: var(--uui-size-space-3) 0 0;
                padding-left: var(--uui-size-space-5);
                border-left: 2px solid var(--uui-color-divider);
                display: grid;
                gap: var(--uui-size-space-3);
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
