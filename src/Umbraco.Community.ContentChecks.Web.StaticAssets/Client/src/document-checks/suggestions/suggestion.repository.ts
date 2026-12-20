import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import { SuggestionService } from "../../api/sdk.gen.js";
import type { SuggestFixResponseModel, SuggestFixStatus } from "../../api/types.gen.js";

/** One block on the way to a field: the block property it sits in and the block's key. */
export interface SuggestFixPathStep {
    propertyAlias: string;
    elementKey: string;
}

export interface SuggestFixRequest {
    contentKey: string;
    culture: string | null;
    segment: string | null;
    propertyAlias: string;
    path: SuggestFixPathStep[];
    /** The open page's value of the top-level field. */
    rootValue: unknown;
    /** Display values already shown, so Try another doesn't repeat them. */
    earlierSuggestions: string[];
}

export interface SuggestFixOutcome {
    status: SuggestFixStatus;
    value: unknown;
    basedOn: unknown;
    displayValue: string | null;
    fixed: string[];
    stillOpen: string[];
    notReChecked: string[];
    reason: string | null;
}

/** The AI provider's failure categories, from the 502 problem details. */
export type SuggestFixFailureCategory = "Transient" | "RateLimited" | "Authentication" | "Blocked" | "Unknown";

export interface SuggestFixError {
    /** The HTTP status; 0 when the request never got an answer. */
    status: number;
    retryAfterSeconds?: number;
    category?: SuggestFixFailureCategory;
}

export interface SuggestFixResult {
    data?: SuggestFixOutcome;
    error?: SuggestFixError;
}

/** What the modal needs from a repository, so a spec can stand in for it. */
export interface SuggestFixSource {
    suggest(request: SuggestFixRequest, signal?: AbortSignal): Promise<SuggestFixResult>;
}

const categories: SuggestFixFailureCategory[] = ["Transient", "RateLimited", "Authentication", "Blocked", "Unknown"];

function toCategory(value: unknown): SuggestFixFailureCategory {
    return categories.find((category) => category === value) ?? "Unknown";
}

function toOutcome(response: SuggestFixResponseModel): SuggestFixOutcome {
    return {
        status: response.status,
        value: response.value ?? null,
        basedOn: response.basedOn ?? null,
        displayValue: response.displayValue ?? null,
        fixed: response.fixed,
        stillOpen: response.stillOpen,
        notReChecked: response.notReChecked,
        reason: response.reason ?? null,
    };
}

/**
 * The 429's wait in seconds. The backoffice's response handling drops headers it doesn't know, so the
 * server also puts it in the body as `retryAfterSeconds`; the `Retry-After` header is the fallback.
 * Undefined when neither is a positive number.
 */
function retryAfterOf(body: { retryAfterSeconds?: unknown } | undefined, response?: Response): number | undefined {
    for (const candidate of [body?.retryAfterSeconds, response?.headers.get("Retry-After")]) {
        const seconds = Number(candidate);
        if (candidate != null && Number.isFinite(seconds) && seconds > 0) return seconds;
    }
    return undefined;
}

/**
 * Asks the server for a suggestion. The only place that calls the suggestion endpoint: it maps the
 * generated types and the failed responses (status, `Retry-After`, the 502's category) to this
 * package's own shapes. Never throws.
 */
export class CcSuggestionRepository implements SuggestFixSource {
    #host: UmbControllerHost;

    constructor(host: UmbControllerHost) {
        this.#host = host;
    }

    async suggest(request: SuggestFixRequest, signal?: AbortSignal): Promise<SuggestFixResult> {
        const result = await tryExecute(this.#host, SuggestionService.postSuggestion({ body: request, signal }), {
            disableNotifications: true,
        });
        if (result.data) return { data: toOutcome(result.data) };

        // A failed response resolves with its body as `error` and keeps the fetch `response`.
        const response = (result as { response?: Response }).response;
        const status = response?.status ?? 0;
        const body = result.error as { category?: unknown; retryAfterSeconds?: unknown } | undefined;
        return {
            error: {
                status,
                retryAfterSeconds: status === 429 ? retryAfterOf(body, response) : undefined,
                category: status === 502 ? toCategory(body?.category) : undefined,
            },
        };
    }
}
