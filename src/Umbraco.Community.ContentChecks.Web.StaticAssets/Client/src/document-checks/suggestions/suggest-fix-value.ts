import { UmbVariantId } from "@umbraco-cms/backoffice/variant";
import type { CheckSummaryPlace } from "../document-checks-summary.types.js";
import type { SuggestFixPathStep } from "./suggestion.repository.js";

/** A block's property entry, as the document holds it. */
interface BlockProperty {
    alias: string;
    value?: unknown;
}

interface BlockData {
    key: string;
    values?: BlockProperty[];
}

/** The blocks of a Block List / Block Grid value, or of a Rich Text value's own blocks. */
function blocksOf(value: unknown): BlockData[] {
    const holder = value as { contentData?: BlockData[]; blocks?: { contentData?: BlockData[] } | null } | undefined;
    return holder?.contentData ?? holder?.blocks?.contentData ?? [];
}

/**
 * A field's value inside the open page's top-level value: the value itself for a field on the page,
 * else the block's property found by walking the path. Undefined when the path no longer matches.
 */
export function valueAt(rootValue: unknown, path: SuggestFixPathStep[], propertyAlias: string): unknown {
    let current = rootValue;
    let block: BlockData | undefined;
    for (const [index, step] of path.entries()) {
        block = blocksOf(current).find((candidate) => candidate.key === step.elementKey);
        const next = path[index + 1];
        if (!block) return undefined;
        if (next) current = block.values?.find((property) => property.alias === next.propertyAlias)?.value;
    }
    return block ? block.values?.find((property) => property.alias === propertyAlias)?.value : rootValue;
}

/** Rich Text is stored as `{ markup, blocks }`. */
export function isRichText(value: unknown): value is { markup: string } {
    return typeof value === "object" && value !== null && typeof (value as { markup?: unknown }).markup === "string";
}

/** Whether a value has nothing in it, for the "Empty" placeholder. */
export function isEmptyValue(value: unknown): boolean {
    if (value === null || value === undefined) return true;
    if (isRichText(value)) return value.markup.trim() === "";
    return typeof value === "string" && value.trim() === "";
}

/** The value with every object's keys in sorted order, so two values with the same content stringify alike. */
function normalize(value: unknown): unknown {
    if (Array.isArray(value)) return value.map(normalize);
    if (value !== null && typeof value === "object") {
        return Object.fromEntries(
            Object.entries(value)
                .sort(([a], [b]) => (a < b ? -1 : a > b ? 1 : 0))
                .map(([key, inner]) => [key, normalize(inner)]),
        );
    }
    return value;
}

/** Two values are the same when their JSON is the same, whatever order the keys are in. */
export function sameValue(a: unknown, b: unknown): boolean {
    return JSON.stringify(normalize(a ?? null)) === JSON.stringify(normalize(b ?? null));
}

/**
 * The variant the page holds the place's top-level property on. A field inside a block can be a Danish one
 * while the Block List that holds it is shared by every language, which the page stores on the invariant
 * variant; asking for it by the field's language reads nothing. Only a field inside a block can tell: its
 * block list must have a value, so a missing one means the property doesn't vary the way the field does.
 */
export function topVariantOf(
    workspace: { getPropertyValue(alias: string, variantId?: UmbVariantId): unknown },
    place: CheckSummaryPlace,
): UmbVariantId {
    const wanted = new UmbVariantId(place.culture ?? null, place.segment ?? null);
    const topAlias = place.path[0]?.propertyAlias;
    if (!topAlias || workspace.getPropertyValue(topAlias, wanted) !== undefined) return wanted;
    return UmbVariantId.CreateInvariant();
}
