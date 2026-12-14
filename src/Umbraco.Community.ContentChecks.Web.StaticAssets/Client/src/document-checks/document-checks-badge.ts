import type { CheckSummaryResponseModel } from "../api/types.gen.js";

export interface ChecksBadge {
    text: string;
    color: "invalid" | "warning";
}

/**
 * The Checks tab badge for a summary: one count of the rows the list shows (Must fix plus
 * Suggestions), red when anything must be fixed, orange when there are only suggestions, and
 * none at all when the list is empty.
 */
export function badgeFromSummary(summary: Pick<CheckSummaryResponseModel, "mustFix" | "suggestions">) {
    const count = summary.mustFix.length + summary.suggestions.length;
    if (count === 0) return undefined;
    const badge: ChecksBadge = { text: String(count), color: summary.mustFix.length > 0 ? "invalid" : "warning" };
    return badge;
}
