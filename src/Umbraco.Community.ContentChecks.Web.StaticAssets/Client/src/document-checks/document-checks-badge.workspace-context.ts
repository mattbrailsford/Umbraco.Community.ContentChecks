import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import type { UmbHintController } from "@umbraco-cms/backoffice/hint";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { CcCheckSummaryServerDataSource } from "./document-checks-summary.server.data-source.js";
import type { CheckSummary } from "./document-checks-summary.types.js";
import { badgeFromSummary } from "./document-checks-badge.js";
import { CC_DOCUMENT_CHECKS_BADGE_CONTEXT } from "./document-checks-badge.context-token.js";
import { CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_VIEW_ALIAS } from "./constants.js";

const FAILURE_HINT_UNIQUE = "content-checks-failures";

export type CheckSummaryStatus = "loading" | "loaded" | "failed";

/**
 * Owns the open document's check summary: loads it, and shows the count on the "Checks" tab badge.
 * The Checks view observes the same summary, so there is one request per refresh.
 *
 * Puts the badge on the "Checks" tab from a `workspaceContext`, which (unlike the `workspaceView`
 * element) is alive for the document workspace's whole lifetime, so the badge shows on open
 * without visiting the tab. The count comes from the same summary the Checks view lists.
 */
export class CcDocumentChecksBadgeWorkspaceContext extends UmbContextBase {
    #contentKey?: string;
    #hints?: UmbHintController;
    #loadId = 0;
    #dataSource: CcCheckSummaryServerDataSource;
    #summary = new UmbBasicState<CheckSummary | undefined>(undefined);
    #status = new UmbBasicState<CheckSummaryStatus>("loading");

    /** The latest summary for the open document; undefined until loaded, or if it couldn't be. */
    readonly summary = this.#summary.asObservable();
    readonly status = this.#status.asObservable();

    constructor(host: UmbControllerHost) {
        super(host, CC_DOCUMENT_CHECKS_BADGE_CONTEXT);
        this.#dataSource = new CcCheckSummaryServerDataSource(this);

        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#hints = context?.view.hints;
            this.observe(
                context?.unique,
                (unique) => {
                    // Clear at once so the last document's badge doesn't linger while this one loads.
                    this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
                    this.#contentKey = unique ?? undefined;
                    this.#summary.setValue(undefined);
                    this.#status.setValue("loading");
                    void this.refresh();
                },
                "_observeUnique",
            );
        });
    }

    /** Reads the summary again and redraws the badge. Call it when results change. */
    async refresh(): Promise<CheckSummary | undefined> {
        const contentKey = this.#contentKey;
        const loadId = ++this.#loadId;

        if (!contentKey) {
            this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
            return undefined;
        }

        const { data: summary } = await this.#dataSource.read(contentKey);

        // A newer refresh, or another document, took over while this one was loading.
        if (loadId !== this.#loadId) return undefined;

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

export default CcDocumentChecksBadgeWorkspaceContext;
