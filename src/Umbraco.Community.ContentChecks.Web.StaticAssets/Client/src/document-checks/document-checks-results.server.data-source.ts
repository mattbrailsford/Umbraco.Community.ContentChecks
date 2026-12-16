import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { ApplicableChecksService, CheckResultsService } from "../api/sdk.gen.js";
import type { ContentCheckAggregateReportEntry } from "../api/types.gen.js";
import type { CheckResultRow } from "./document-checks-results.types.js";

interface CheckNames {
    checkTypeName: string;
    checkName?: string;
    policyName: string;
}

function whereOf(aggregate: ContentCheckAggregateReportEntry) {
    const steps = aggregate.path.map((step) => `${step.propertyAlias} #${step.index}`);
    const aliases = (aggregate.entry.result.targets ?? []).flatMap((target) =>
        target.propertyAlias ? [target.propertyAlias] : [],
    );
    const parts = [...steps, ...[...new Set(aliases)]];
    return parts.length > 0 ? parts.join(" › ") : "Page";
}

export function toResultRows(
    entries: ContentCheckAggregateReportEntry[],
    names: ReadonlyMap<string, CheckNames>,
): CheckResultRow[] {
    return entries.map((aggregate) => {
        const { entry } = aggregate;
        const known = names.get(entry.checkKey);
        return {
            checkType: known?.checkTypeName ?? entry.checkTypeAlias,
            policyName: known?.policyName,
            checkName: known?.checkName,
            where: whereOf(aggregate),
            level: entry.requirementLevel,
            status: entry.result.status,
            message: entry.result.message,
        };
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
