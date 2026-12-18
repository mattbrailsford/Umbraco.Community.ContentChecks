import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { CcCheckResultsServerDataSource } from "../document-checks-results.server.data-source.js";
import type { CheckResultRow } from "../document-checks-results.types.js";

const STATUS_TAGS: Record<
    CheckResultRow["status"],
    { color: "positive" | "warning" | "danger" | "default"; labelKey: string; look?: "placeholder" }
> = {
    Pass: { color: "positive", labelKey: "contentChecksStatus_pass" },
    Warn: { color: "warning", labelKey: "contentChecksStatus_warn" },
    Fail: { color: "danger", labelKey: "contentChecksStatus_fail" },
    NotApplicable: { color: "default", labelKey: "contentChecksStatus_notApplicable" },
    NotEvaluated: { color: "default", labelKey: "contentChecksStatus_notChecked", look: "placeholder" },
};

const LEVEL_KEYS: Record<string, string> = {
    Mandatory: "contentChecksLevels_mandatory",
    Recommended: "contentChecksLevels_recommended",
    Optional: "contentChecksLevels_optional",
};

/** Fail first, then Warn, then what couldn't be checked, then Pass. */
const STATUS_ORDER: Record<CheckResultRow["status"], number> = {
    Fail: 0,
    Warn: 1,
    NotEvaluated: 2,
    NotApplicable: 2,
    Pass: 3,
};

const LEVEL_ORDER: Record<string, number> = { Mandatory: 0, Recommended: 1, Optional: 2 };

/** By status, then level. The sort is stable, so rows that tie stay in page order. */
function sortRows(rows: CheckResultRow[]): CheckResultRow[] {
    return [...rows].sort(
        (a, b) =>
            STATUS_ORDER[a.status] - STATUS_ORDER[b.status] ||
            (LEVEL_ORDER[a.level] ?? 3) - (LEVEL_ORDER[b.level] ?? 3),
    );
}

/** Reads a document's results. A test swaps this for a fake. */
export interface CheckResultsSource {
    read(contentKey: string, culture?: string): Promise<{ data?: CheckResultRow[]; error?: unknown }>;
}

/**
 * The admin details table: every result the last run stored, as the results endpoint reports them.
 * Failures come first and passed checks are folded behind a toggle. It sits straight on the page, with no box or heading. Reads again when `checkedAtUtc` changes, so
 * a new run shows up while it is open.
 */
@customElement("cc-checks-details")
export class CcChecksDetailsElement extends UmbLitElement {
    @property()
    contentKey = "";

    /** The culture whose results to read; leave it out for an invariant document. */
    @property()
    culture?: string;

    /** The time of the last run; a new value means there are new results to read. */
    @property()
    checkedAtUtc?: string;

    /** Where the results come from. Defaults to the Management API. */
    @property({ attribute: false })
    source?: CheckResultsSource;

    @state()
    private _rows?: CheckResultRow[];

    @state()
    private _failed = false;

    @state()
    private _showPassed = false;

    #loadId = 0;

    override willUpdate(changed: Map<string, unknown>) {
        if (
            changed.has("contentKey") ||
            changed.has("culture") ||
            changed.has("checkedAtUtc") ||
            changed.has("source")
        ) {
            void this.#load();
        }
    }

    async #load() {
        if (!this.contentKey) return;
        const loadId = ++this.#loadId;
        const source = this.source ?? new CcCheckResultsServerDataSource(this);
        const { data, error } = await source.read(this.contentKey, this.culture);
        // A newer read started meanwhile; only the latest answer is drawn.
        if (loadId !== this.#loadId) return;
        this._failed = !!error || !data;
        this._rows = data;
    }

    override render() {
        if (this._failed) return html`<p class="note">${this.localize.term("contentChecksDetails_loadFailed")}</p>`;
        if (!this._rows) return html`<uui-loader-bar></uui-loader-bar>`;

        if (this._rows.length === 0)
            return html`<p class="note">${this.localize.term("contentChecksDetails_noResults")}</p>`;

        const sorted = sortRows(this._rows);
        const passed = sorted.filter((row) => row.status === "Pass");
        const shown = this._showPassed ? sorted : sorted.filter((row) => row.status !== "Pass");

        return html`
            ${
                shown.length > 0
                    ? html`<uui-table
                          class="cc-details"
                          aria-label=${this.localize.term("contentChecksLabels_checkResults")}>
                          <uui-table-head>
                              <uui-table-head-cell
                                  >${this.localize.term("contentChecksLabels_result")}</uui-table-head-cell
                              >
                              <uui-table-head-cell class="level-cell"
                                  >${this.localize.term("contentChecksLabels_level")}</uui-table-head-cell
                              >
                              <uui-table-head-cell
                                  >${this.localize.term("contentChecksLabels_check")}</uui-table-head-cell
                              >
                              <uui-table-head-cell
                                  >${this.localize.term("contentChecksLabels_where")}</uui-table-head-cell
                              >
                          </uui-table-head>
                          ${shown.map((row) => this.#renderRow(row))}
                      </uui-table>`
                    : nothing
            }
            ${passed.length > 0 ? this.#renderToggle(passed.length) : nothing}
        `;
    }

    #renderToggle(count: number) {
        return html`<button
            type="button"
            class="toggle"
            aria-expanded=${this._showPassed ? "true" : "false"}
            @click=${() => (this._showPassed = !this._showPassed)}>
            ${
                this._showPassed
                    ? this.localize.term("contentChecksDetails_hidePassed", count)
                    : this.localize.term("contentChecksDetails_showPassed", count)
            }
        </button>`;
    }

    /** Every level is a secondary tag: Mandatory red, Recommended orange, Optional blue (UUI's default colour is blue only in the light theme, so Optional overrides it). */
    #renderLevel(level: string) {
        const color = level === "Mandatory" ? "danger" : level === "Recommended" ? "warning" : "default";
        const blue = level === "Optional" ? "blue" : "";
        const levelKey = LEVEL_KEYS[level];
        const levelText = levelKey ? this.localize.term(levelKey) : level;
        return html`<uui-tag
            class="level ${blue}"
            color=${color}
            look="secondary"
            aria-label=${this.localize.term("contentChecksDetails_levelOf", levelText)}
            >${levelText}</uui-tag
        >`;
    }

    #renderRow(row: CheckResultRow) {
        const tag = STATUS_TAGS[row.status];
        const checkLabel = row.checkName || row.checkType;
        const name = row.criterionName ? `${checkLabel} › ${row.criterionName}` : checkLabel;
        const typeLine = [row.checkName ? row.checkType : "", row.policyName].filter(Boolean).join(" · ");
        return html`
            <uui-table-row>
                <uui-table-cell
                    ><uui-tag color=${tag.color} look=${tag.look ?? "primary"}
                        >${this.localize.term(tag.labelKey)}</uui-tag
                    >
                    <div class="meta">${row.message}</div>
                    ${(row.snippets ?? []).map((snippet) => html`<div class="meta snippet">${snippet}</div>`)}</uui-table-cell
                >
                <uui-table-cell class="level-cell">${this.#renderLevel(row.level)}</uui-table-cell>
                <uui-table-cell>
                    <div class="name">${name}</div>
                    ${typeLine ? html`<div class="meta">${typeLine}</div>` : nothing}
                </uui-table-cell>
                <uui-table-cell>${row.where}</uui-table-cell>
            </uui-table-row>
        `;
    }

    static override styles = css`
        uui-table-cell {
            vertical-align: top;
        }
        .meta,
        .note {
            color: var(--uui-color-text-alt);
            font-size: var(--uui-type-small-size);
        }
        .meta {
            margin-top: var(--uui-size-space-1);
        }
        .snippet {
            font-family: monospace;
            overflow-wrap: anywhere;
        }
        .level {
            font-size: var(--uui-type-small-size);
        }
        .level.blue {
            --color-standalone: var(--uui-color-selected-standalone);
        }
        .level-cell {
            width: 1%;
            white-space: nowrap;
        }
        .toggle {
            margin-top: var(--uui-size-space-3);
            padding: var(--uui-size-space-1) 0;
            border: 0;
            background: none;
            color: var(--uui-color-interactive);
            font: inherit;
            font-size: var(--uui-type-small-size);
            cursor: pointer;
        }
        .toggle:hover {
            color: var(--uui-color-interactive-emphasis);
            text-decoration: underline;
        }
        .toggle:focus-visible {
            outline: 2px solid var(--uui-color-focus);
            outline-offset: 2px;
        }
    `;
}

export default CcChecksDetailsElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-details": CcChecksDetailsElement;
    }
}
