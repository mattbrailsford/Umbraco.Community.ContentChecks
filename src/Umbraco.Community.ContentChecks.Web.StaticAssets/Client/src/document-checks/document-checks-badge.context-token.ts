import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { CcDocumentChecksBadgeWorkspaceContext } from "./document-checks-badge.workspace-context.js";
import { CONTENT_CHECKS_DOCUMENT_CHECKS_BADGE_WORKSPACE_CONTEXT_ALIAS } from "./constants.js";

/** Lets the Checks view tell the tab badge that results changed, e.g. when a run finishes. */
export const CC_DOCUMENT_CHECKS_BADGE_CONTEXT = new UmbContextToken<CcDocumentChecksBadgeWorkspaceContext>(
    CONTENT_CHECKS_DOCUMENT_CHECKS_BADGE_WORKSPACE_CONTEXT_ALIAS,
);
