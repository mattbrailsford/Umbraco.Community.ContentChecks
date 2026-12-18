import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
import type { CcSuggestFixModalData } from "./suggest-fix.modal-token.js";

/** "searchDescription" to "Search description": the field's name when the row doesn't carry it. */
function nameOf(alias: string) {
    const words = alias.replace(/([a-z0-9])([A-Z])/g, "$1 $2").toLowerCase();
    return words.charAt(0).toUpperCase() + words.slice(1);
}

/**
 * What the modal needs from a row and one of its places. The row's `where` is the tab, then block
 * names, then (for a field on the page) the field's name; the modal wants only the part before the
 * blocks (the tab and the first block property) and ends with the field's name, so the place's own
 * block names fill the middle. A field inside a block isn't named by the row, so its alias is
 * turned into words.
 */
export function suggestFixModalData(item: CheckSummaryItem, place: CheckSummaryPlace): CcSuggestFixModalData {
    if (place.path.length > 0) {
        const tabNames = place.tabAlias ? 1 : 0;
        // A merged row names only what its places share; if that stops before the block property,
        // the property's name comes from its alias.
        const where = item.where.slice(0, tabNames + 1);
        if (where.length <= tabNames) where.push(nameOf(place.path[0].propertyAlias));
        return {
            place,
            where,
            fieldName: nameOf(place.propertyAlias),
            instruction: item.instruction,
        };
    }
    // A row whose places share one field names it last; a merged row of different fields doesn't.
    const sharesField = item.places.every((p) => p.propertyAlias === place.propertyAlias && p.path.length === 0);
    return {
        place,
        where: sharesField ? item.where.slice(0, -1) : item.where,
        fieldName: (sharesField ? item.where[item.where.length - 1] : undefined) ?? nameOf(place.propertyAlias),
        instruction: item.instruction,
    };
}
