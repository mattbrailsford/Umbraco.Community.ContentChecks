import { css, customElement, html, nothing, property, state } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { CcCheckResultsServerDataSource } from "../document-checks-results.server.data-source.js";
import type { CheckResultRow } from "../document-checks-results.types.js";

const STATUS_TAGS: Record<
    CheckResultRow["status"],
    { color: "positive" | "warning" | "danger" | "default"; label: string }
> = {
    Pass: { color: "positive", label: "Pass" },
    Warn: { color: "warning", label: "Warn" },
    Fail: { color: "danger", label: "Fail" },
    NotApplicable: { color: "default", label: "Not applicable" },
    NotEvaluated: { color: "default", label: "Not checked" },
};

/** Reads a document's results. A test swaps this for a fake. */
export interface CheckResultsSource {
    read(contentKey: string): Promise<{ data?: CheckResultRow[]; error?: unknown }>;
}

/**
 * The admin details table: every result the last run stored, as the results endpoint reports them.
 * It sits straight on the page, with no box or heading. Reads again when `checkedAtUtc` changes, so
 * a new run shows up while it is open.
 */
@customElement("cc-checks-details")
export class CcChecksDetailsElement extends UmbLitElement {
    @property()
    contentKey = "";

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

    #loadId = 0;

    override willUpdate(changed: Map<string, unknown>) {
        if (changed.has("contentKey") || changed.has("checkedAtUtc") || changed.has("source")) {
            void this.#load();
        }
    }

    async #load() {
        if (!this.contentKey) return;
        const loadId = ++this.#loadId;
        const source = this.source ?? new CcCheckResultsServerDataSource(this);
        const { data, error } = await source.read(this.contentKey);
        // A newer read started meanwhile; only the latest answer is drawn.
        if (loadId !== this.#loadId) return;
        this._failed = !!error || !data;
        this._rows = data;
    }

    override render() {
        if (this._failed)
            return html`<p class="note">We couldn't load the details. Close and open them to try again.</p>`;
        if (!this._rows) return html`<uui-loader-bar></uui-loader-bar>`;

        if (this._rows.length === 0) return html`<p class="note">No results to show.</p>`;

        return html`
            <uui-table class="cc-details" aria-label="Every check that ran">
                <uui-table-head>
                    <uui-table-head-cell>Check</uui-table-head-cell>
                    <uui-table-head-cell>Where</uui-table-head-cell>
                    <uui-table-head-cell>Level</uui-table-head-cell>
                    <uui-table-head-cell>Result</uui-table-head-cell>
                </uui-table-head>
                ${this._rows.map((row) => this.#renderRow(row))}
            </uui-table>
        `;
    }

    #renderRow(row: CheckResultRow) {
        const tag = STATUS_TAGS[row.status];
        const context = [row.policyName, row.checkName].filter(Boolean).join(" · ");
        return html`
            <uui-table-row>
                <uui-table-cell
                    >${row.checkType}${context ? html`<div class="meta">${context}</div>` : nothing}</uui-table-cell
                >
                <uui-table-cell>${row.where}</uui-table-cell>
                <uui-table-cell>${row.level}</uui-table-cell>
                <uui-table-cell
                    ><uui-tag color=${tag.color} look="secondary">${tag.label}</uui-tag>
                    <div class="meta">${row.message}</div></uui-table-cell
                >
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
    `;
}

export default CcChecksDetailsElement;

declare global {
    interface HTMLElementTagNameMap {
        "cc-checks-details": CcChecksDetailsElement;
    }
}
