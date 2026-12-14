import type { CheckSummaryStep } from "../document-checks-summary.types.js";

type BlockValueEntry = { alias: string; value?: unknown };
type BlockData = { key: string; values?: BlockValueEntry[] };

function parse(value: unknown): { contentData?: BlockData[] } | undefined {
    if (typeof value === "string") {
        try {
            return parse(JSON.parse(value));
        } catch {
            return undefined;
        }
    }
    return value && typeof value === "object" ? (value as { contentData?: BlockData[] }) : undefined;
}

/**
 * The current values of the block a path leads to (alias to value, as the block editor feeds its
 * label), read from the open document: the first step's property is read from the document, each
 * later step from the block before it. Undefined when any block on the way can't be found, e.g.
 * it has been removed since the run.
 */
export function resolveBlockValues(
    getPropertyValue: (alias: string) => unknown,
    steps: ReadonlyArray<Pick<CheckSummaryStep, "propertyAlias" | "elementKey">>,
): Record<string, unknown> | undefined {
    let content: Record<string, unknown> | undefined;
    for (const step of steps) {
        const propertyValue = content ? content[step.propertyAlias] : getPropertyValue(step.propertyAlias);
        const block = parse(propertyValue)?.contentData?.find((b) => b.key === step.elementKey);
        if (!block) return undefined;
        content = Object.fromEntries((block.values ?? []).map((v) => [v.alias, v.value]));
    }
    return content;
}
