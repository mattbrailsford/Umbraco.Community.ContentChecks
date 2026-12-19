import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { CheckSummaryPlace } from "../document-checks-summary.types.js";
import type { SuggestFixOutcome } from "./suggestion.repository.js";

export interface CcSuggestFixModalData {
    /** The place the editor wants a suggestion for. */
    place: CheckSummaryPlace;
    /** The row's names that come before the place's blocks: the tab, then the block property. */
    where: string[];
    /** The field's own name, the last part of the box heading. */
    fieldName: string;
    /** What the row asks the editor to do; shown as "To fix" while the suggestion is being written. */
    instruction?: string;
    /** How serious the row is, for the dot beside "To fix"; unknown when the caller can't tell. */
    level?: "danger" | "warning";
}

export interface CcSuggestFixModalValue {
    /** The suggestion the editor chose to apply. */
    suggestion: SuggestFixOutcome;
    /** The field's value before Apply, so Undo can put it back. */
    previousValue: unknown;
    /** What the field held right after Apply, so Undo can tell a later edit from it. */
    appliedValue: unknown;
}

export const CC_SUGGEST_FIX_MODAL = new UmbModalToken<CcSuggestFixModalData, CcSuggestFixModalValue>(
    "ContentChecks.Modal.SuggestFix",
    { modal: { type: "sidebar", size: "medium" } },
);
