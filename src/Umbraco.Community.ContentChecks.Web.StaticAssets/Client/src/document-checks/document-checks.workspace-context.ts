import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import { HubConnectionBuilder } from "@umbraco-cms/backoffice/external/signalr";
import { UMB_AUTH_CONTEXT } from "@umbraco-cms/backoffice/auth";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UMB_SERVER_CONTEXT } from "@umbraco-cms/backoffice/server";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { EvaluationService } from "../api/sdk.gen.js";
import { CcCheckRun, type RunDeps, type RunProgress } from "./document-checks-run.js";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import type { UmbHintController } from "@umbraco-cms/backoffice/hint";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { CcCheckSummaryServerDataSource } from "./document-checks-summary.server.data-source.js";
import type { CheckSummary } from "./document-checks-summary.types.js";
import { badgeFromSummary } from "./document-checks-badge.js";
import { CC_DOCUMENT_CHECKS_CONTEXT } from "./document-checks.context-token.js";
import { placeKey } from "./place-key.js";
import type { CheckSummaryPlace } from "./document-checks-summary.types.js";
import { CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_VIEW_ALIAS } from "./constants.js";

/**
 * Must match `Constants.ManagementApi.RunHubPath` in `Umbraco.Community.ContentChecks.Web` --
 * where `ContentCheckRunHub` is mapped to.
 */
const RUN_HUB_PATH = "/umbraco/content-checks/run-hub";

const FAILURE_HINT_UNIQUE = "content-checks-failures";

/** A suggestion applied to the open page: what the field held before, for Undo. */
export interface AppliedSuggestion {
    previousValue: unknown;
    /** What the field held right after Apply. */
    appliedValue: unknown;
}

export type CheckSummaryStatus = "loading" | "loaded" | "failed";

/**
 * Owns the open document's check summary: loads it, and shows the count on the "Checks" tab badge.
 * The Checks view observes the same summary, so there is one request per refresh.
 *
 * Also owns the run the Checks view starts, so a run outlives the tab: leaving and coming back shows
 * it still going, and when it ends the summary is read again whichever tab is open.
 *
 * Puts the badge on the "Checks" tab from a `workspaceContext`, which (unlike the `workspaceView`
 * element) is alive for the document workspace's whole lifetime, so the badge shows on open
 * without visiting the tab. The count comes from the same summary the Checks view lists.
 */
export class CcDocumentChecksWorkspaceContext extends UmbContextBase {
    #contentKey?: string;
    #hints?: UmbHintController;
    #lastPersisted?: unknown;
    #loadId = 0;
    #latest: Promise<CheckSummary | undefined> = Promise.resolve(undefined);
    #dataSource: Pick<CcCheckSummaryServerDataSource, "read">;
    #runDeps: RunDeps;
    #run?: CcCheckRun;
    #summary = new UmbBasicState<CheckSummary | undefined>(undefined);
    #status = new UmbBasicState<CheckSummaryStatus>("loading");
    #culture = new UmbBasicState<string | undefined>(undefined);
    #variesByCulture?: boolean;
    #isRunning = new UmbBasicState(false);
    #progress = new UmbBasicState<RunProgress | undefined>(undefined);
    #applied = new UmbBasicState<ReadonlyMap<string, AppliedSuggestion>>(new Map());

    /** The latest summary for the open document; undefined until loaded, or if it couldn't be. */
    readonly summary = this.#summary.asObservable();
    readonly status = this.#status.asObservable();
    /** The culture of the variant being edited; undefined for an invariant document. */
    readonly culture = this.#culture.asObservable();
    /** True while a run started from the Checks view is going. */
    readonly isRunning = this.#isRunning.asObservable();
    readonly progress = this.#progress.asObservable();
    /** The suggestions applied to the open page and not saved yet, by place. Lasts until a save, a new run or leaving the page. */
    readonly applied = this.#applied.asObservable();

    /** Umbraco passes its own extra arguments to a workspace context's constructor, so take only the host. */
    constructor(host: UmbControllerHost) {
        super(host, CC_DOCUMENT_CHECKS_CONTEXT);
        this.#runDeps = this._createRunDeps();
        this.#dataSource = this._createDataSource();

        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#hints = context?.view.hints;
            this.observe(
                context?.unique,
                (unique) => {
                    // Clear at once so the last document's badge doesn't linger while this one loads.
                    this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
                    this.#contentKey = unique ?? undefined;
                    this.#lastPersisted = undefined;
                    this.clearApplied();
                    this.#endRun();
                    this.#summary.setValue(undefined);
                    this.#status.setValue("loading");
                    void this.refresh();
                },
                "_observeUnique",
            );
            // A variant document is read once its active variant is known, so the first read carries a culture.
            this.observe(
                context?.variesByCulture,
                (variesByCulture) => {
                    if (variesByCulture === this.#variesByCulture) return;
                    this.#variesByCulture = variesByCulture;
                    if (this.#contentKey) void this.refresh();
                },
                "_observeVariesByCulture",
            );
            // Results are stored per culture (never per segment), so read the ones for the variant being edited.
            this.observe(
                context?.splitView.firstActiveVariantInfo,
                (variant) => {
                    const culture = variant?.culture ?? undefined;
                    if (culture === this.#culture.getValue()) return;
                    this.#culture.setValue(culture);
                    if (this.#contentKey) void this.refresh();
                },
                "_observeActiveVariant",
            );
            // A save (or publish) replaces the persisted data, and the stored results may now be stale.
            this.observe(
                context?.persistedData,
                (persisted) => {
                    const changed = this.#lastPersisted && persisted !== this.#lastPersisted;
                    // Saved: what was applied is in the page now, and Undo no longer has anything to put back.
                    if (changed) this.clearApplied();
                    // A new document's first save is the first time there is anything to read.
                    if (persisted && (changed || this.#status.getValue() === "failed")) void this.refresh();
                    this.#lastPersisted = persisted ?? undefined;
                },
                "_observePersisted",
            );
        });
    }

    /** Starts a run on the open document. Does nothing without a saved document or while one is going. */
    async startRun(): Promise<void> {
        const contentKey = this.#contentKey;
        if (!contentKey || this.#isRunning.getValue()) return;

        this.#isRunning.setValue(true);
        this.#progress.setValue(undefined);
        this.clearApplied();
        const run = new CcCheckRun(this.#runDeps, {
            onProgress: (progress) => this.#progress.setValue(progress),
            onError: (message) => void this.#notifyError(message),
            onSettled: (outcome) => {
                // A failed run leaves the last state as it was; a finished one changed what's stored.
                this.#endRun();
                if (outcome === "finished") void this.refresh();
            },
        });
        this.#run = run;
        await run.start(contentKey);
    }

    /** Remembers that a suggestion was applied to the place, with the field's value from before and after. */
    markApplied(place: CheckSummaryPlace, previousValue: unknown, appliedValue: unknown) {
        this.#applied.setValue(new Map(this.#applied.getValue()).set(placeKey(place), { previousValue, appliedValue }));
    }

    getApplied(place: CheckSummaryPlace): AppliedSuggestion | undefined {
        return this.#applied.getValue().get(placeKey(place));
    }

    /** Forgets one place's applied suggestion (Undo), or every one when no place is given. */
    clearApplied(place?: CheckSummaryPlace) {
        if (!place) {
            if (this.#applied.getValue().size > 0) this.#applied.setValue(new Map());
            return;
        }
        const next = new Map(this.#applied.getValue());
        if (next.delete(placeKey(place))) this.#applied.setValue(next);
    }

    #endRun() {
        this.#run?.stop();
        this.#run = undefined;
        this.#isRunning.setValue(false);
        this.#progress.setValue(undefined);
    }

    /** Where the summary is read from. Tests override it. */
    protected _createDataSource(): Pick<CcCheckSummaryServerDataSource, "read"> {
        return new CcCheckSummaryServerDataSource(this);
    }

    /** How a run is started and watched. Tests override it. */
    protected _createRunDeps(): RunDeps {
        return {
            startRun: async (contentKey) => {
                const { data, error } = await tryExecute(
                    this,
                    EvaluationService.postEvaluation({ body: { contentKeys: [contentKey] } }),
                );
                return error || !data ? undefined : data.runId;
            },
            getRun: async (runId) => {
                const { data, error } = await tryExecute(
                    this,
                    EvaluationService.getEvaluationByRunId({ path: { runId } }),
                    {
                        disableNotifications: true,
                    },
                );
                return error || !data ? undefined : data;
            },
            createHub: async () => {
                const [authContext, serverContext] = await Promise.all([
                    this.getContext(UMB_AUTH_CONTEXT),
                    this.getContext(UMB_SERVER_CONTEXT),
                ]);
                if (!authContext || !serverContext) return undefined;

                return new HubConnectionBuilder()
                    .withUrl(`${serverContext.getServerUrl()}${RUN_HUB_PATH}`, {
                        accessTokenFactory: () => authContext.getLatestToken(),
                    })
                    .withAutomaticReconnect()
                    .build();
            },
        };
    }

    async #notifyError(message: string) {
        const notificationContext = await this.getContext(UMB_NOTIFICATION_CONTEXT);
        notificationContext?.peek("danger", { data: { headline: "Content checks", message } });
    }

    override destroy() {
        this.#run?.stop();
        this.#run = undefined;
        super.destroy();
    }

    /**
     * Reads the summary again and redraws the badge. Call it when results change. A refresh that a
     * newer one overtakes resolves to the newer one's summary, so callers always get the latest.
     */
    refresh(): Promise<CheckSummary | undefined> {
        const loadId = ++this.#loadId;
        const request = this.#load(loadId);
        this.#latest = request;
        return request;
    }

    async #load(loadId: number): Promise<CheckSummary | undefined> {
        const contentKey = this.#contentKey;

        if (!contentKey) {
            this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
            // A document with no key (a new one, not saved yet) has nothing to load.
            this.#summary.setValue(undefined);
            this.#status.setValue("failed");
            return undefined;
        }

        // Still waiting to learn whether the document varies, or which variant is open: stay on loading.
        if (this.#variesByCulture === undefined || (this.#variesByCulture && this.#culture.getValue() === undefined)) {
            return undefined;
        }

        // Try again from a failed load shows the loading state until the new read ends.
        if (this.#status.getValue() === "failed") this.#status.setValue("loading");

        const { data: summary } = await this.#dataSource.read(contentKey, this.#culture.getValue());

        // A newer refresh, or another document, took over while this one was loading.
        if (loadId !== this.#loadId) return this.#latest;

        this.#summary.setValue(summary);
        this.#status.setValue(summary ? "loaded" : "failed");

        this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
        const badge = summary ? badgeFromSummary(summary) : undefined;
        if (badge) {
            this.#hints?.addOne({
                unique: FAILURE_HINT_UNIQUE,
                path: [CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_VIEW_ALIAS],
                ...badge,
            });
        }

        return summary;
    }
}

export default CcDocumentChecksWorkspaceContext;
