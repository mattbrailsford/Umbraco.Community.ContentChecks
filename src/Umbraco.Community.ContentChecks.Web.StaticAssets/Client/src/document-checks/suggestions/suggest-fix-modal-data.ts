import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
import type { CcSuggestFixModalData } from "./suggest-fix.modal-token.js";

/** "searchDescription" to "Search description": the last resort when no name came with the place. */
function nameOf(alias: string) {
    const words = alias.replace(/([a-z0-9])([A-Z])/g, "$1 $2").toLowerCase();
    return words.charAt(0).toUpperCase() + words.slice(1);
}

/**
 * What the modal needs from a row and one of its places: the tab, then the block property (for a
 * field in a block), then the field's name last. The names come from the place itself, since a merged
 * row's `where` holds only what its places share. Names the place lacks fall back to the row's `where`,
 * then to the alias turned into words.
 */
export function suggestFixModalData(item: CheckSummaryItem, place: CheckSummaryPlace): CcSuggestFixModalData {
    const sharesField = item.places.every((p) => p.propertyAlias === place.propertyAlias && p.path.length === 0);
    const tabName = place.tabName ?? (place.tabAlias ? item.where[0] : undefined);
    // A field on the page, from a server that sent no tab name: the row's own names, minus the field.
    const where = tabName ? [tabName] : place.path.length > 0 ? [] : sharesField ? item.where.slice(0, -1) : item.where;
    if (place.path.length > 0) {
        const first = place.path[0];
        where.push(first.propertyName ?? item.where[where.length] ?? nameOf(first.propertyAlias));
    }
    const sharedName = sharesField ? item.where[item.where.length - 1] : undefined;
    return {
        place,
        where,
        fieldName: place.fieldName ?? sharedName ?? nameOf(place.propertyAlias),
        instruction: item.instruction,
    };
}
