import { UmbContextToken } from "@umbraco-cms/backoffice/context-api";
import type { CcDocumentChecksWorkspaceContext } from "./document-checks.workspace-context.js";
import { CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_CONTEXT_ALIAS } from "./constants.js";

/** The open document's checks: its summary and run, shared by the Checks view and the tab badge. */
export const CC_DOCUMENT_CHECKS_CONTEXT = new UmbContextToken<CcDocumentChecksWorkspaceContext>(
    CONTENT_CHECKS_DOCUMENT_CHECKS_WORKSPACE_CONTEXT_ALIAS,
);
