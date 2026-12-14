import type { CheckSummaryItem } from "./document-checks-summary.types.js";

/**
 * How many things an editor has to look at in a list of rows: each place counts, and a row
 * about the whole page counts once. (The tab badge counts rows, not places.)
 */
export function countPlaces(items: Array<Pick<CheckSummaryItem, "places">>) {
    return items.reduce((sum, item) => sum + Math.max(1, item.places.length), 0);
}

export function plural(count: number, singular: string, pluralForm = `${singular}s`) {
    return count === 1 ? singular : pluralForm;
}
