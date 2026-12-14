import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import type { UmbHintController } from "@umbraco-cms/backoffice/hint";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { CheckSummaryService } from "../api/sdk.gen.js";
import { badgeFromSummary } from "./document-checks-badge.js";
import { CC_DOCUMENT_CHECKS_BADGE_CONTEXT } from "./document-checks-badge.context-token.js";
import { CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_VIEW_ALIAS } from "./constants.js";

const FAILURE_HINT_UNIQUE = "content-checks-failures";

/**
 * Puts the badge on the "Checks" tab from a `workspaceContext`, which (unlike the `workspaceView`
 * element) is alive for the document workspace's whole lifetime, so the badge shows on open
 * without visiting the tab. The count comes from the same summary the Checks view lists.
 */
export class CcDocumentChecksBadgeWorkspaceContext extends UmbContextBase {
    #contentKey?: string;
    #hints?: UmbHintController;
    #loadId = 0;

    constructor(host: UmbControllerHost) {
        super(host, CC_DOCUMENT_CHECKS_BADGE_CONTEXT);

        this.consumeContext(UMB_DOCUMENT_WORKSPACE_CONTEXT, (context) => {
            this.#hints = context?.view.hints;
            this.observe(
                context?.unique,
                (unique) => {
                    // Clear at once so the last document's badge doesn't linger while this one loads.
                    this.#hints?.removeOne(FAILURE_HINT_UNIQUE);
                    this.#contentKey = unique ?? undefined;
                    void this.refresh();
                },
                "_observeUnique",
            );
        });
    }

    /** Reads the summary again and redraws the badge. Call it when results change. */
    async refresh() {
        const contentKey = this.#contentKey;
        const hints = this.#hints;
        const loadId = ++this.#loadId;
        if (!hints) return;

        if (!contentKey) {
            hints.removeOne(FAILURE_HINT_UNIQUE);
            return;
        }

        const { data: summary } = await tryExecute(
            this,
            CheckSummaryService.getCheckSummaryByContentKey({ path: { contentKey } }),
            { disableNotifications: true },
        );

        // A newer refresh, or another document, took over while this one was loading.
        if (loadId !== this.#loadId) return;

        hints.removeOne(FAILURE_HINT_UNIQUE);
        const badge = summary ? badgeFromSummary(summary) : undefined;
        if (!badge) return;

        hints.addOne({
            unique: FAILURE_HINT_UNIQUE,
            path: [CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_VIEW_ALIAS],
            ...badge,
        });
    }
}

export default CcDocumentChecksBadgeWorkspaceContext;
