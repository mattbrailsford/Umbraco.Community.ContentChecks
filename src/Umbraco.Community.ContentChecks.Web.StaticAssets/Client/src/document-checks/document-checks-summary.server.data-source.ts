import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { CheckSummaryService } from "../api/sdk.gen.js";
import type { CheckSummaryItemResponseModel, CheckSummaryResponseModel } from "../api/types.gen.js";
import type { CheckSummary, CheckSummaryItem } from "./document-checks-summary.types.js";

function toItem(item: CheckSummaryItemResponseModel): CheckSummaryItem {
    return {
        key: item.key,
        instruction: item.instruction,
        guidance: item.guidance ?? undefined,
        where: item.where,
        isWholePage: item.isWholePage,
        namesBlock: item.namesBlock,
        places: item.places.map((place) => ({
            propertyAlias: place.propertyAlias,
            tabAlias: place.tabAlias ?? undefined,
            tabName: place.tabName ?? undefined,
            fieldName: place.fieldName ?? undefined,
            advice: place.advice ?? undefined,
            quote: place.quote ?? undefined,
            culture: place.culture ?? undefined,
            segment: place.segment ?? undefined,
            canSuggest: place.canSuggest,
            path: place.path.map((step) => ({
                propertyAlias: step.propertyAlias,
                propertyName: step.propertyName,
                elementKey: step.elementKey,
                labelTemplate: step.labelTemplate ?? undefined,
                fallbackLabel: step.fallbackLabel,
            })),
        })),
    };
}

export function toSummary(response: CheckSummaryResponseModel): CheckSummary {
    return {
        state: response.state,
        checkedAtUtc: response.checkedAtUtc ?? undefined,
        isStale: response.isStale,
        mustFix: response.mustFix.map(toItem),
        suggestions: response.suggestions.map(toItem),
        passedCount: Number(response.passedCount),
        notEvaluatedCount: Number(response.notEvaluatedCount),
        skippedCount: Number(response.skippedCount),
        skippedMandatoryCount: Number(response.skippedMandatoryCount),
        blocksPublish: response.blocksPublish,
        blocksPublishFromSkipped: response.blocksPublishFromSkipped,
        blocksPublishFromNotEvaluated: response.blocksPublishFromNotEvaluated,
        totalCount: Number(response.totalCount),
        canRun: response.canRun,
    };
}

/** Server data source for a document's check summary. The only place that talks to the summary endpoint. */
export class CcCheckSummaryServerDataSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    /** Reads the summary for one culture; leave it out for an invariant document. */
    async read(contentKey: string, culture?: string) {
        const { data, error } = await tryExecute(
            this.#host,
            CheckSummaryService.getCheckSummaryByContentKey({
                path: { contentKey },
                query: { culture },
            }),
            { disableNotifications: true },
        );
        if (error || !data) {
            return { error };
        }

        return { data: toSummary(data) };
    }
}
