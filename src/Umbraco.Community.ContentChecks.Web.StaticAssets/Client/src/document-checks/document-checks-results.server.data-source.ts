import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ApplicableChecksService, CheckResultsService } from "../api/sdk.gen.js";
import type { ContentCheckAggregateReportEntry, ContentCheckCriterionResult } from "../api/types.gen.js";
import type { CheckResultRow } from "./document-checks-results.types.js";

interface CheckNames {
    checkTypeName: string;
    checkName?: string;
    policyName: string;
}

type Step = ContentCheckAggregateReportEntry["path"][number];
type Target = ContentCheckCriterionResult["targets"][number];

function stepsText(steps: Step[]) {
    return steps.map((step) => `${step.propertyAlias} #${step.index}`);
}

function whereOf(aggregate: ContentCheckAggregateReportEntry) {
    const aliases = (aggregate.entry.result.targets ?? []).flatMap((target) =>
        target.propertyAlias ? [target.propertyAlias] : [],
    );
    const parts = [...stepsText(aggregate.path), ...[...new Set(aliases)]];
    return parts.length > 0 ? parts.join(" › ") : "Page";
}

/** One target's place: the block path to it, then its property. A target with no property (or the page head) reads "Page". */
function placeOf(aggregatePath: Step[], target: Target) {
    const parts = [...stepsText(target.path ?? aggregatePath), ...(target.propertyAlias ? [target.propertyAlias] : [])];
    return parts.length > 0 ? parts.join(" › ") : "Page";
}

function criterionWhere(aggregate: ContentCheckAggregateReportEntry, criterion: ContentCheckCriterionResult) {
    const places = [...new Set(criterion.targets.map((target) => placeOf(aggregate.path, target)))];
    return places.length > 0 ? places.join(", ") : whereOf(aggregate);
}

/**
 * A topic result (it has criteria) becomes one row per criterion that needs attention, plus one rolled-up Pass row
 * for the criteria that passed. Not-applicable criteria are left out: they neither passed nor have anything to fix.
 * A topic with nothing left to show falls back to its own single row.
 * A result without criteria stays one row.
 */
export function toResultRows(
    entries: ContentCheckAggregateReportEntry[],
    names: ReadonlyMap<string, CheckNames>,
): CheckResultRow[] {
    return entries.flatMap((aggregate) => {
        const { entry } = aggregate;
        const known = names.get(entry.checkKey);
        const base = {
            checkType: known?.checkTypeName ?? entry.checkTypeAlias,
            policyName: known?.policyName,
            checkName: known?.checkName,
            level: entry.requirementLevel,
        };
        const topicRow: CheckResultRow = {
            ...base,
            where: whereOf(aggregate),
            status: entry.result.status,
            message: entry.result.message,
        };
        const criteria = entry.result.criteria;
        if (!criteria || criteria.length === 0) return [topicRow];

        const applicable = criteria.filter((criterion) => criterion.status !== "NotApplicable");
        const passed = applicable.filter((criterion) => criterion.status === "Pass").length;
        const rows: CheckResultRow[] = applicable
            .filter((criterion) => criterion.status !== "Pass")
            .map((criterion) => ({
                ...base,
                criterionName: criterion.name,
                where: criterionWhere(aggregate, criterion),
                status: criterion.status,
                message: criterion.message,
                snippets: criterion.targets.flatMap((target) => (target.element ? [target.element.snippet] : [])),
            }));
        if (passed > 0) {
            const noun = passed === 1 ? "criterion" : "criteria";
            rows.push({
                ...base,
                where: "–",
                status: "Pass",
                message: rows.length > 0 ? `All ${passed} other ${noun} passed` : `All ${passed} ${noun} passed`,
            });
        }
        // Every criterion was not applicable: show the topic's own result, as for a non-topic check.
        return rows.length > 0 ? rows : [topicRow];
    });
}

/** Server data source for the admin details table. The only place that talks to the results endpoints. */
export class CcCheckResultsServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    async read(contentKey: string, culture?: string) {
        // The applicable checks only give names, so a failure there just leaves the alias fallback.
        const [{ data, error }, applicable] = await Promise.all([
            tryExecute(
                this.#host,
                CheckResultsService.getCheckResultsByContentKey({ path: { contentKey }, query: { culture } }),
                {
                    disableNotifications: true,
                },
            ),
            tryExecute(
                this.#host,
                ApplicableChecksService.getApplicableChecksByContentKey({ path: { contentKey }, query: { culture } }),
                {
                    disableNotifications: true,
                },
            ),
        ]);
        if (error || !data) {
            return { error };
        }

        const names = new Map<string, CheckNames>();
        for (const target of applicable.data ?? []) {
            for (const match of target.policyMatches) {
                for (const check of match.checks) {
                    if (!names.has(check.checkKey)) {
                        names.set(check.checkKey, {
                            checkTypeName: check.checkTypeName,
                            checkName: check.checkName ?? undefined,
                            policyName: match.policyName,
                        });
                    }
                }
            }
        }

        return { data: toResultRows(data.entries, names) };
    }
}
