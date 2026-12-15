import type { CheckSummaryStatus } from "./document-checks-badge.workspace-context.js";
import type { CheckSummary } from "./document-checks-summary.types.js";

/**
 * What the status card at the top of the Checks view says. "loading" has no card (the view shows a
 * loader); the rest each draw one.
 */
export type CheckCardState =
    "loading" | "failed" | "unsaved" | "never" | "noChecks" | "checking" | "changed" | "allPassed" | "checked";

export function cardStateOf(input: {
    status: CheckSummaryStatus;
    summary?: CheckSummary;
    isRunning: boolean;
    /** The open document has never been saved, so there is nothing to read or check yet. */
    isNew?: boolean;
}): CheckCardState {
    const { status, summary, isRunning, isNew } = input;
    if (isNew) return "unsaved";
    if (isRunning) return "checking";
    if (status === "loading") return "loading";
    if (status === "failed" || !summary) return "failed";
    if (summary.state === "NoChecks") return "noChecks";
    if (summary.state === "NeverChecked") return "never";
    if (summary.isStale) return "changed";
    const nothingToFix = summary.mustFix.length === 0 && summary.suggestions.length === 0;
    if (nothingToFix && summary.notEvaluatedCount === 0 && summary.totalCount > 0) return "allPassed";
    return "checked";
}

/**
 * The last results (the panels and the foot) show under the card in these states. All passed and No
 * checks are the card alone; the view adds the passed line (with Show details) under All passed for admins.
 */
export function showsLastResults(state: CheckCardState, summary?: CheckSummary) {
    return summary?.state === "Checked" && ["checked", "changed", "checking"].includes(state);
}
