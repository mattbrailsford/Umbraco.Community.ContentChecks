import { css, customElement, html, state } from "@umbraco-cms/backoffice/external/lit";
import { HubConnectionBuilder, type HubConnection } from "@umbraco-cms/backoffice/external/signalr";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbTextStyles } from "@umbraco-cms/backoffice/style";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UMB_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_SERVER_CONTEXT } from "@umbraco-cms/backoffice/server";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ApplicableChecksService, CheckResultsService, EvaluationService, PoliciesService } from "../api/sdk.gen.js";
import type {
    ApplicableCheckTargetResponseModel,
    ApplicableCheckResponseModel,
    ApplicablePolicyMatchResponseModel,
    ContentCheckAggregateReport,
    ContentCheckReportEntry,
    ContentCheckStatus,
    EvaluationItemResponseModel,
    EvaluationRunResponseModel,
    RequirementLevel,
} from "../api/types.gen.js";
import { CC_DOCUMENT_CHECKS_BADGE_CONTEXT } from "./document-checks-badge.context-token.js";
import type {
    CcDocumentChecksBadgeWorkspaceContext,
    CheckSummaryStatus,
} from "./document-checks-badge.workspace-context.js";
import type { CheckSummary } from "./document-checks-summary.types.js";
import { formatRelativeTime } from "./format-relative-time.js";
import { countPlaces } from "./summary-counts.js";
import "./components/checks-foot.element.js";
import "./components/checks-panel.element.js";
import "./components/checks-status-card.element.js";

/**
 * Must match `Constants.ManagementApi.RunHubPath` in `Umbraco.Community.ContentChecks.Web` --
 * where `ContentCheckRunHub` is mapped to.
 */
const RUN_HUB_PATH = "/umbraco/content-checks/run-hub";

/**
 * How a check's outcome rolls up for the summary bar and its row's dot colour. A Fail or Warn
 * splits by requirement level rather than landing in one shared "failed" bucket -- a Mandatory
 * failure is the one that actually blocks something, so it's the one that should read as urgent
 * (red); a Recommended/Optional one still needs fixing, just not as loudly (orange).
 */
type StatusBucket = "mandatoryFailed" | "recommendedFailed" | "passed" | "notEvaluated";

type LegacyCheckCounts = {
    mandatoryFailed: number;
    recommendedFailed: number;
    passed: number;
    notEvaluated: number;
    total: number;
};

function bucketOf(status: ContentCheckStatus | undefined, requirementLevel: RequirementLevel): StatusBucket {
    if (status === "Fail" || status === "Warn")
        return requirementLevel === "Mandatory" ? "mandatoryFailed" : "recommendedFailed";
    if (status === "Pass") return "passed";
    return "notEvaluated";
}

function pluralize(count: number, singular: string, plural = `${singular}s`) {
    return count === 1 ? singular : plural;
}

/**
 * A check's config is a free-form JSON blob (`PolicyCheckModel.config`), shaped per check type. Only
 * checks built around a single target property (e.g. `RequiredPropertyCheck`) expose a
 * `propertyAlias` key -- other check kinds simply won't have one, which is fine, the meta line just
 * omits it.
 */
function extractPropertyAlias(config: unknown): string | undefined {
    if (config && typeof config === "object" && "propertyAlias" in config) {
        const value = (config as Record<string, unknown>).propertyAlias;
        return typeof value === "string" ? value : undefined;
    }
    return undefined;
}

/**
 * A page with a stored run (state Checked) shows the to-do list drawn from the check summary. Any
 * other state, or a summary that couldn't be loaded, still shows the older per-check panel below.
 *
 * That older panel:
 * One panel, not two: renders resolution's own per-item Applicable Checks as pending rows, then
 * fills each row in place -- either from the last completed run's persisted results (loaded on
 * open, so a previous run's outcome shows without needing to re-run) or as a live run reports new
 * ones. No separate "results" view to reconcile against the pending one.
 */
@customElement("cc-document-checks-workspace-view")
export class CcDocumentChecksWorkspaceViewElement extends UmbLitElement {
    @state()
    private _contentKey?: string;

    @state()
    private _targets: ApplicableCheckTargetResponseModel[] = [];

    /** The check summary the Checked state is drawn from. Owned by the badge context. */
    @state()
    private _summary?: CheckSummary;

    @state()
    private _summaryStatus: CheckSummaryStatus = "loading";

    /** True while the older per-check panel's own data loads. */
    @state()
    private _isLoadingLegacy = false;

    @state()
    private _isRunning = false;

    /** Keyed by `${JSON.stringify(path)}::${checkKey}` so a result can be matched back to its pending row. */
    @state()
    private _resultsByKey: Map<string, ContentCheckReportEntry> = new Map();

    /** Set once a report (persisted or live) with at least one entry has been applied. */
    @state()
    private _ranAtUtc?: string;

    /** Keyed by `checkKey`, sourced from each check's policy config, e.g. `{ propertyAlias: "metaDescription" }`. */
    @state()
    private _propertyAliasByCheckKey: Map<string, string> = new Map();

    /** Ticks periodically so the "Last run X ago" label stays fresh without user interaction. */
    @state()
    private _now = Date.now();

    #connection?: HubConnection;
    #clockTimer?: ReturnType<typeof setInterval>;
    #badgeContext?: CcDocumentChecksBadgeWorkspaceContext;
    #legacyKey?: string;
    #documentContext?: typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;

    constructor() {
        super();
        this.consumeContext(UMB_ENTITY_CONTEXT, (context) => {
            this.observe(
                context?.unique,
                (unique) => {
                    if (unique && unique !== this._contentKey) {
                        this._contentKey = unique;
                        this.#legacyKey = undefined;
                        void this.#loadLegacyIfNeeded();
                    }
                },
                "_observeUnique",
            );
        });
        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#documentContext = context;
        });
        this.consumeContext(CC_DOCUMENT_CHECKS_BADGE_CONTEXT, (context) => {
            this.#badgeContext = context;
            this.observe(
                context?.summary,
                (summary) => {
                    this._summary = summary;
                    void this.#loadLegacyIfNeeded();
                },
                "_observeSummary",
            );
            this.observe(
                context?.status,
                (status) => {
                    this._summaryStatus = status ?? "loading";
                    void this.#loadLegacyIfNeeded();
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
        this.#connection?.stop();
        clearInterval(this.#clockTimer);
    }

    /**
     * Any state but Checked (or a summary that couldn't load) draws the older per-check panel, so
     * its data loads once per document, when the summary says it is needed.
     */
    async #loadLegacyIfNeeded() {
        if (this._summaryStatus === "loading" || this._summary?.state === "Checked") return;
        if (!this._contentKey || this.#legacyKey === this._contentKey) return;

        this.#legacyKey = this._contentKey;
        this._isLoadingLegacy = true;
        await this.#loadApplicableChecks();
        this._isLoadingLegacy = false;
    }

    async #loadApplicableChecks() {
        if (!this._contentKey) return;
        this._resultsByKey = new Map();
        this._ranAtUtc = undefined;

        const [{ data: targets }, { data: report }] = await Promise.all([
            tryExecute(
                this,
                ApplicableChecksService.getApplicableChecksByContentKey({ path: { contentKey: this._contentKey } }),
            ),
            tryExecute(
                this,
                CheckResultsService.getCheckResultsByContentKey({ path: { contentKey: this._contentKey } }),
            ),
        ]);

        this._targets = targets ?? [];
        if (report) {
            this.#applyReport(report);
        }

        await this.#loadPropertyAliases(this._targets);
    }

    async #loadPropertyAliases(targets: ApplicableCheckTargetResponseModel[]) {
        const policyKeys = [
            ...new Set(targets.flatMap((target) => target.policyMatches.map((match) => match.policyKey))),
        ];

        const policies = await Promise.all(
            policyKeys.map((key) => tryExecute(this, PoliciesService.getPoliciesByKey({ path: { key } }))),
        );

        const next = new Map<string, string>();
        for (const { data: policy } of policies) {
            if (!policy) continue;
            for (const check of policy.checks) {
                const propertyAlias = extractPropertyAlias(check.config);
                if (propertyAlias) next.set(check.key, propertyAlias);
            }
        }
        this._propertyAliasByCheckKey = next;
    }

    /**
     * Keyed by `checkKey`, not `checkTypeAlias` -- two checks can run the same check type at the same
     * location with different config (e.g. two "required property" checks testing different
     * properties), and `checkTypeAlias` alone can't tell them apart.
     */
    #resultKey(path: unknown, checkKey: string) {
        return `${JSON.stringify(path)}::${checkKey}`;
    }

    #statusOf(
        target: ApplicableCheckTargetResponseModel,
        check: ApplicableCheckResponseModel,
    ): ContentCheckStatus | undefined {
        return this._resultsByKey.get(this.#resultKey(target.path, check.checkKey))?.result.status;
    }

    async #onRun() {
        if (!this._contentKey || this._isRunning) return;

        this._isRunning = true;
        this._resultsByKey = new Map();

        const { data: startData, error: startError } = await tryExecute(
            this,
            EvaluationService.postEvaluation({ body: { contentKeys: [this._contentKey] } }),
        );

        if (startError || !startData) {
            await this.#notifyError("Could not start the run.");
            this._isRunning = false;
            return;
        }

        await this.#watchRun(startData.runId);
    }

    /**
     * Watches a run over the backoffice's own SignalR hub, joining the run's group so the server
     * pushes progress as it happens -- no polling. `JoinRun` also replays whatever's already
     * known about the run as soon as it's joined, so a client that connects after some (or all)
     * items have already finished -- a fast run, or a slow page load -- still sees their state,
     * not just what happens from the moment it joins.
     */
    async #watchRun(runId: string) {
        const [authContext, serverContext] = await Promise.all([
            this.getContext(UMB_AUTH_CONTEXT),
            this.getContext(UMB_SERVER_CONTEXT),
        ]);

        if (!authContext || !serverContext) {
            await this.#notifyError("Could not watch the run.");
            this._isRunning = false;
            return;
        }

        this.#connection = new HubConnectionBuilder()
            .withUrl(`${serverContext.getServerUrl()}${RUN_HUB_PATH}`, {
                accessTokenFactory: () => authContext.getLatestToken(),
            })
            .withAutomaticReconnect()
            .build();

        this.#connection.on("progress", (item: EvaluationItemResponseModel) => this.#applyItemResult(item));
        this.#connection.on("complete", (run: EvaluationRunResponseModel) => {
            run.items.forEach((item) => this.#applyItemResult(item));
            this.#stopWatching();
        });

        try {
            await this.#connection.start();
            await this.#connection.invoke("JoinRun", runId);
        } catch {
            // The hub connection itself failed (e.g. a proxy blocking the WebSocket upgrade) --
            // fall back to a single read of whatever's been persisted so far rather than leaving
            // every row stuck on "Not run yet".
            await this.#notifyError("Could not watch the run.");
            await this.#refreshResults();
            this.#stopWatching();
        }
    }

    async #notifyError(message: string) {
        const notificationContext = await this.getContext(UMB_NOTIFICATION_CONTEXT);
        notificationContext?.peek("danger", { data: { headline: "Content checks", message } });
    }

    #stopWatching() {
        this.#connection?.stop();
        this.#connection = undefined;
        this._isRunning = false;
        void this.#onRunEnded();
    }

    /** The run changed what's stored: the badge context reads the summary again (and redraws the badge). */
    async #onRunEnded() {
        const summary = await this.#badgeContext?.refresh();
        if (summary?.state !== "Checked") {
            await this.#refreshResults();
        }
    }

    async #refreshResults() {
        if (!this._contentKey) return;
        const { data: report } = await tryExecute(
            this,
            CheckResultsService.getCheckResultsByContentKey({ path: { contentKey: this._contentKey } }),
        );
        if (report) {
            this.#applyReport(report);
        }
    }

    #applyItemResult(item: EvaluationItemResponseModel) {
        if (item.error) {
            this.#notifyError(item.error);
            return;
        }
        if (!item.report) return;

        this.#applyReport(item.report);
    }

    #applyReport(report: ContentCheckAggregateReport) {
        const next = new Map(this._resultsByKey);
        for (const entry of report.entries) {
            next.set(this.#resultKey(entry.path, entry.entry.checkKey), entry.entry);
        }
        this._resultsByKey = next;
        if (report.ranAtUtc) {
            this._ranAtUtc = report.ranAtUtc;
        }
    }

    #computeSummary(): LegacyCheckCounts {
        let mandatoryFailed = 0;
        let recommendedFailed = 0;
        let passed = 0;
        let notEvaluated = 0;

        for (const target of this._targets) {
            for (const match of target.policyMatches) {
                for (const check of match.checks) {
                    const bucket = bucketOf(this.#statusOf(target, check), check.requirementLevel);
                    if (bucket === "mandatoryFailed") mandatoryFailed++;
                    else if (bucket === "recommendedFailed") recommendedFailed++;
                    else if (bucket === "passed") passed++;
                    else notEvaluated++;
                }
            }
        }

        return {
            mandatoryFailed,
            recommendedFailed,
            passed,
            notEvaluated,
            total: mandatoryFailed + recommendedFailed + passed + notEvaluated,
        };
    }

    #renderProgressBar(summary: LegacyCheckCounts) {
        const pct = (count: number) => (summary.total === 0 ? 0 : (count / summary.total) * 100);

        return html`
            <div class="progress-bar">
                <div class="segment mandatoryFailed" style="width:${pct(summary.mandatoryFailed)}%"></div>
                <div class="segment recommendedFailed" style="width:${pct(summary.recommendedFailed)}%"></div>
                <div class="segment passed" style="width:${pct(summary.passed)}%"></div>
                <div class="segment notEvaluated" style="width:${pct(summary.notEvaluated)}%"></div>
            </div>
            <div class="legend">
                <span class="legend-item"
                    ><span class="dot mandatoryFailed"></span>${summary.mandatoryFailed} mandatory failed</span
                >
                <span class="legend-item"
                    ><span class="dot recommendedFailed"></span>${summary.recommendedFailed} recommended failed</span
                >
                <span class="legend-item"><span class="dot passed"></span>${summary.passed} passed</span>
                <span class="legend-item"
                    ><span class="dot notEvaluated"></span>${summary.notEvaluated} not evaluated</span
                >
            </div>
        `;
    }

    #renderSummary() {
        const policyInstanceCount = this._targets.flatMap((t) => t.policyMatches).length;
        const totalCheckCount = this._targets.flatMap((t) => t.policyMatches).flatMap((m) => m.checks).length;
        const hasRun = this._ranAtUtc !== undefined;

        let headline: string;
        let subtext: string;

        if (!hasRun) {
            headline = "Not run yet";
            subtext = `${policyInstanceCount} ${pluralize(policyInstanceCount, "policy instance", "policy instances")} ${
                policyInstanceCount === 1 ? "applies" : "apply"
            } to this document. ${totalCheckCount} ${pluralize(totalCheckCount, "check")} will run.`;
        } else {
            const summary = this.#computeSummary();
            const failed = summary.mandatoryFailed + summary.recommendedFailed;
            if (failed > 0) {
                headline = `${failed} ${pluralize(failed, "check")} failed`;
                subtext =
                    summary.mandatoryFailed > 0 && summary.recommendedFailed > 0
                        ? `${summary.mandatoryFailed} mandatory, ${summary.recommendedFailed} recommended.`
                        : summary.mandatoryFailed > 0
                          ? `${summary.mandatoryFailed} mandatory ${pluralize(summary.mandatoryFailed, "check")} failed.`
                          : `${summary.recommendedFailed} recommended ${pluralize(summary.recommendedFailed, "check")} failed.`;
            } else {
                headline = "All checks passed";
                subtext =
                    summary.notEvaluated > 0
                        ? `${summary.notEvaluated} ${pluralize(summary.notEvaluated, "check")} not evaluated.`
                        : "Nothing to fix.";
            }
        }

        return html`
            <uui-box class="summary-card">
                <div class="summary-top">
                    <div>
                        <h3>${headline}</h3>
                        <p class="summary-sub">${subtext}</p>
                    </div>
                    <div class="summary-actions">
                        ${hasRun ? html`<span class="last-run">Last run ${formatRelativeTime(this._ranAtUtc!, this._now)}</span>` : ""}
                        <uui-button
                            label=${hasRun ? "Run again" : "Run checks"}
                            look="primary"
                            ?disabled=${this._isRunning || totalCheckCount === 0}
                            @click=${this.#onRun}>
                            ${this._isRunning ? html`<uui-loader-circle></uui-loader-circle>` : hasRun ? "Run again" : "Run checks"}
                        </uui-button>
                    </div>
                </div>
                ${hasRun ? this.#renderProgressBar(this.#computeSummary()) : ""}
            </uui-box>
        `;
    }

    /**
     * A Warn always renders as its own "Warning" pill, regardless of requirement level -- it's a
     * different concept from a Fail (a check that ran and flagged a concern, not a hard failure).
     * A Fail keeps the word "Failed" either way; only its colour drops from red to orange for a
     * Recommended/Optional check, since that's the one that isn't actually blocking anything.
     */
    #renderCheckStatus(status: ContentCheckStatus | undefined, requirementLevel: RequirementLevel) {
        if (!status) {
            return this._isRunning
                ? html`<uui-loader-circle></uui-loader-circle>`
                : html`<span class="status-text muted">Not evaluated</span>`;
        }
        if (status === "Fail")
            return html`<uui-tag color=${requirementLevel === "Mandatory" ? "danger" : "warning"}>Failed</uui-tag>`;
        if (status === "Warn") return html`<uui-tag color="warning">Warning</uui-tag>`;
        if (status === "Pass") return html`<span class="status-text positive">Passed</span>`;
        return html`<span class="status-text muted">Not evaluated</span>`;
    }

    #renderCheck(target: ApplicableCheckTargetResponseModel, check: ApplicableCheckResponseModel) {
        const entry = this._resultsByKey.get(this.#resultKey(target.path, check.checkKey));
        const status = entry?.result.status;
        const bucket = bucketOf(status, check.requirementLevel);

        // For a nested target, name the actual property/element chain reached to find it (e.g.
        // "heroBlock #2 / seoSettings") rather than just its own type -- the type alone doesn't
        // say where on the page it is, which matters most for a Cascading match sitting several
        // blocks deep.
        const scope =
            target.path.length === 0
                ? "On this document"
                : `On ${target.path.map((step) => `${step.propertyAlias} #${step.index}`).join(" / ")}`;
        const propertyAlias = this._propertyAliasByCheckKey.get(check.checkKey);
        const meta = [check.requirementLevel, propertyAlias].filter(Boolean).join(" · ");

        const subtitle = entry ? entry.result.message : this._isRunning ? "Running…" : "Not evaluated yet";

        return html`
            <div class="check-row">
                <span class="status-dot ${bucket}"></span>
                <div class="check-body">
                    <div class="check-title">${check.checkName || check.checkTypeName}</div>
                    <div class="check-subtitle ${entry ? "" : "pending"}">${subtitle}</div>
                    <div class="check-meta">${meta} — ${scope}</div>
                </div>
                <div class="check-status">${this.#renderCheckStatus(status, check.requirementLevel)}</div>
            </div>
        `;
    }

    #renderPolicyCount(target: ApplicableCheckTargetResponseModel, match: ApplicablePolicyMatchResponseModel) {
        if (this._ranAtUtc === undefined) {
            return html`<span class="policy-count muted"
                >${match.checks.length} ${pluralize(match.checks.length, "check")}</span
            >`;
        }

        const buckets = match.checks.map((check) => bucketOf(this.#statusOf(target, check), check.requirementLevel));
        const mandatoryFailed = buckets.filter((b) => b === "mandatoryFailed").length;
        const recommendedFailed = buckets.filter((b) => b === "recommendedFailed").length;
        const failed = mandatoryFailed + recommendedFailed;
        if (failed > 0) {
            return html`<span class="policy-count ${mandatoryFailed > 0 ? "danger" : "warning"}"
                >${failed} failed</span
            >`;
        }

        const notEvaluated = buckets.filter((b) => b === "notEvaluated").length;
        if (notEvaluated === match.checks.length) {
            return html`<span class="policy-count muted"
                >${match.checks.length} ${pluralize(match.checks.length, "check")}</span
            >`;
        }

        return html`<span class="policy-count positive">All passed</span>`;
    }

    #renderPolicyCard(target: ApplicableCheckTargetResponseModel, match: ApplicablePolicyMatchResponseModel) {
        // The content type the POLICY is configured against (e.g. "Seo Base"), not the type of
        // whatever's actually being checked -- a Composition/Cascading match applies here
        // precisely because this content's own type composes or inherits that type, so naming the
        // resolved target instead would just repeat this document's own type. Falls back to the
        // resolved target's type if the policy's own type has since been deleted. The actual
        // nested location (for a Cascading match) is shown per-row instead, in the meta line.
        const scopeLabel = match.contentTypeName ?? target.contentTypeAlias;
        const verb = match.provenance === "Direct" ? "on" : "via";

        return html`
            <uui-box class="policy-card" .headline=${match.policyName}>
                <uui-tag slot="header" look="outline">${match.provenance}</uui-tag>
                <span slot="header" class="policy-scope">${verb} ${scopeLabel}</span>
                <span slot="header-actions">${this.#renderPolicyCount(target, match)}</span>
                ${match.checks.map((check) => this.#renderCheck(target, check))}
            </uui-box>
        `;
    }

    #getPropertyValue = (alias: string) => this.#documentContext?.getPropertyValue(alias);

    #renderChecked(summary: CheckSummary) {
        return html`
            <div class="checked">
                <cc-checks-status-card
                    .mustFixCount=${countPlaces(summary.mustFix)}
                    .suggestionCount=${summary.suggestions.length}
                    .checkedAtUtc=${summary.checkedAtUtc}
                    .now=${this._now}
                    ?running=${this._isRunning}
                    @check-again=${this.#onRun}></cc-checks-status-card>
                <cc-checks-panel
                    heading="Must fix"
                    tone="danger"
                    .items=${summary.mustFix}
                    .openScope=${this._contentKey ?? ""}
                    .getPropertyValue=${this.#getPropertyValue}></cc-checks-panel>
                <cc-checks-panel
                    heading="Suggestions"
                    tone="warning"
                    .items=${summary.suggestions}
                    .openScope=${this._contentKey ?? ""}
                    .getPropertyValue=${this.#getPropertyValue}></cc-checks-panel>
                <cc-checks-foot
                    .passedCount=${summary.passedCount}
                    .notEvaluatedCount=${summary.notEvaluatedCount}
                    ?blocksPublish=${summary.blocksPublish}></cc-checks-foot>
            </div>
        `;
    }

    override render() {
        const isLoading = this._summaryStatus === "loading" || this._isLoadingLegacy;
        if (!isLoading && this._summary?.state === "Checked") return this.#renderChecked(this._summary);

        return html`
            ${
                isLoading
                    ? html`<uui-loader-bar></uui-loader-bar>`
                    : this._targets.length === 0
                      ? html`<p class="placeholder-text">No check policies apply to this content.</p>`
                      : html`
                            ${this.#renderSummary()}
                            ${this._targets.flatMap((target) =>
                                target.policyMatches.map((match) => this.#renderPolicyCard(target, match)),
                            )}
                        `
            }
        `;
    }

    static override styles = [
        UmbTextStyles,
        css`
            :host {
                display: block;
                padding: var(--uui-size-layout-1);
            }
            uui-box {
                margin-bottom: var(--uui-size-space-4);
            }
            .checked {
                display: flex;
                flex-direction: column;
                gap: var(--uui-size-layout-1);
                max-width: 1000px;
            }
            .summary-top {
                display: flex;
                align-items: flex-start;
                justify-content: space-between;
                gap: var(--uui-size-space-5);
            }
            .summary-top h3 {
                margin: 0;
            }
            .summary-sub {
                margin: var(--uui-size-space-2) 0 0;
                color: var(--uui-color-text-alt);
            }
            .summary-actions {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-4);
                flex-shrink: 0;
            }
            .last-run {
                color: var(--uui-color-text-alt);
                font-size: 0.85rem;
                white-space: nowrap;
            }
            .progress-bar {
                display: flex;
                height: 8px;
                border-radius: 4px;
                overflow: hidden;
                margin-top: var(--uui-size-space-6);
                background: var(--uui-color-disabled, #e0e0e0);
            }
            .segment {
                height: 100%;
            }
            .segment.mandatoryFailed,
            .dot.mandatoryFailed,
            .status-dot.mandatoryFailed {
                background: var(--uui-color-danger, #ee2b53);
            }
            .segment.recommendedFailed,
            .dot.recommendedFailed,
            .status-dot.recommendedFailed {
                background: var(--uui-color-warning, #f4a52a);
            }
            .segment.passed,
            .dot.passed,
            .status-dot.passed {
                background: var(--uui-color-positive, #43c17a);
            }
            .segment.notEvaluated,
            .dot.notEvaluated,
            .status-dot.notEvaluated {
                background: var(--uui-color-disabled, #cacaca);
            }
            .dot.notEvaluated,
            .status-dot.notEvaluated {
                border: 1px solid var(--uui-color-disabled-standalone, #b3b3b3);
            }
            .legend {
                display: flex;
                flex-wrap: wrap;
                gap: var(--uui-size-space-2) var(--uui-size-space-5);
                margin-top: var(--uui-size-space-3);
                font-size: 0.85rem;
                color: var(--uui-color-text-alt);
            }
            .legend-item {
                display: flex;
                align-items: center;
                gap: var(--uui-size-space-2);
            }
            .dot {
                box-sizing: border-box;
                width: 8px;
                height: 8px;
                border-radius: 50%;
                display: inline-block;
            }
            .policy-scope {
                color: var(--uui-color-text-alt);
                font-size: 0.9rem;
            }
            .policy-count {
                font-size: 0.9rem;
            }
            .policy-count.danger {
                color: var(--uui-color-danger-standalone, #d42054);
                font-weight: 600;
            }
            .policy-count.warning {
                color: var(--uui-color-warning-standalone, #a35200);
                font-weight: 600;
            }
            .policy-count.positive {
                color: var(--uui-color-positive-standalone, #3a8547);
            }
            .policy-count.muted {
                color: var(--uui-color-text-alt);
            }
            .check-row {
                display: flex;
                align-items: flex-start;
                gap: var(--uui-size-space-4);
                padding: var(--uui-size-space-4) 0;
            }
            .check-row + .check-row {
                border-top: 1px solid var(--uui-color-divider);
            }
            .check-row:last-child {
                padding-bottom: 0;
            }
            .check-row:first-of-type {
                padding-top: 0;
            }
            .status-dot {
                box-sizing: border-box;
                width: 8px;
                height: 8px;
                border-radius: 50%;
                flex-shrink: 0;
                margin-top: 6px;
            }
            .check-body {
                flex: 1;
                min-width: 0;
            }
            .check-title {
                font-weight: 600;
            }
            .check-subtitle {
                color: var(--uui-color-text-alt);
                font-size: 0.9rem;
                margin-top: 2px;
            }
            .check-subtitle.pending {
                opacity: 0.65;
            }
            .check-meta {
                color: var(--uui-color-text-alt);
                font-size: 0.8rem;
                margin-top: var(--uui-size-space-2);
                opacity: 0.6;
            }
            .check-status {
                flex-shrink: 0;
                padding-top: 2px;
            }
            .status-text.muted {
                color: var(--uui-color-text-alt);
            }
            .status-text.positive {
                color: var(--uui-color-positive-standalone, #3a8547);
            }
            .placeholder-text {
                color: var(--uui-color-text-alt);
                font-style: italic;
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
