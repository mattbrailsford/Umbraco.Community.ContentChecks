import type { CheckSummaryPlace } from "./document-checks-summary.types.js";

/** What a place is remembered under: its field, its blocks, its language and segment. */
export function placeKey(place: CheckSummaryPlace): string {
    const blocks = place.path.map((step) => `${step.propertyAlias}:${step.elementKey}`).join("/");
    return [place.propertyAlias, blocks, place.culture ?? "", place.segment ?? ""].join("|");
}
