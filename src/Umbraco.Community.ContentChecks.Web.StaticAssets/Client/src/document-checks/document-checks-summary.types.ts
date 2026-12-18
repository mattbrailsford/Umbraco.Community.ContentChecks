/** One block on the way to a place: the block property it sits in and the block's name. */
export interface CheckSummaryStep {
    propertyAlias: string;
    elementKey: string;
    labelTemplate?: string;
    fallbackLabel: string;
}

export interface CheckSummaryPlace {
    propertyAlias: string;
    tabAlias?: string;
    path: CheckSummaryStep[];
    advice?: string;
    /** Plain text naming the item the place is about (a heading's text, a link, an image's file name). */
    quote?: string;
    /** The culture the place's value is in; null for an invariant field. */
    culture?: string;
    /** The segment the place's value is in; null for a field with no segment. */
    segment?: string;
    /** AI can suggest a fix for this place (the Suggest a fix button shows). */
    canSuggest: boolean;
}

/** What a place is remembered under: its field, its blocks, its language and segment. */
export function placeKey(place: CheckSummaryPlace): string {
    const blocks = place.path.map((step) => `${step.propertyAlias}:${step.elementKey}`).join("/");
    return [place.propertyAlias, blocks, place.culture ?? "", place.segment ?? ""].join("|");
}

/**
 * One to-do row. `where` is names, in this order: the tab (only when `places[0].tabAlias` is set),
 * then for each block step the block property's name and the block's name, then the field's name
 * (only for a field that isn't inside a block). A merged row's `where` is just the part its places
 * share, so only a row with exactly one place can map entries back to its `path`.
 */
export interface CheckSummaryItem {
    key: string;
    instruction: string;
    guidance?: string;
    where: string[];
    places: CheckSummaryPlace[];
    isWholePage: boolean;
    /** The instruction is an open sentence ("Add an answer"); the view finishes it with " to " and the block's label. */
    namesBlock: boolean;
}

export interface CheckSummary {
    state: "NoChecks" | "NeverChecked" | "Checked";
    checkedAtUtc?: string;
    isStale: boolean;
    mustFix: CheckSummaryItem[];
    suggestions: CheckSummaryItem[];
    passedCount: number;
    notEvaluatedCount: number;
    /** Skipped because a blocking check failed; they run once the must-fix items are fixed. */
    skippedCount: number;
    /** How many of the skipped checks are Mandatory (a subset of skippedCount). */
    skippedMandatoryCount: number;
    blocksPublish: boolean;
    /** Publishing is blocked because a check was skipped. */
    blocksPublishFromSkipped: boolean;
    /** Publishing is blocked because a check couldn't be evaluated or has no fresh result. */
    blocksPublishFromNotEvaluated: boolean;
    totalCount: number;
    /** The user may start a run on the page (Update permission); without it they only read results. */
    canRun: boolean;
}
