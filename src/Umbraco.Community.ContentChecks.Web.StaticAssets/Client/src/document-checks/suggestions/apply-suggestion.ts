import type { UmbElement } from "@umbraco-cms/backoffice/element-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UmbLocalizationController } from "@umbraco-cms/backoffice/localization-api";
import { umbConfirmModal } from "@umbraco-cms/backoffice/modal";
import { escapeHTML } from "@umbraco-cms/backoffice/utils";
import { tryExecute } from "@umbraco-cms/backoffice/resources";
import type { PropertyValueOperationRequestModel } from "@umbraco-ai/core";
import type { CheckSummaryPlace } from "../document-checks-summary.types.js";
import { isEmptyValue, sameValue, topVariantOf, valueAt } from "./suggest-fix-value.js";

/** The page Apply and Undo work on. */
type DocumentContext = typeof UMB_DOCUMENT_WORKSPACE_CONTEXT.TYPE;

/** What Apply needs to place a value: the field, the suggested value and what it was written from. */
export interface ApplySuggestionRequest {
    place: CheckSummaryPlace;
    value: unknown;
    basedOn: unknown;
    /** The field's name, for the "Replace your changes?" question. */
    fieldName?: string;
}

/** What Undo needs: the field, the value it held before Apply, and the value Apply left in it. */
export interface UndoSuggestionRequest {
    place: CheckSummaryPlace;
    previousValue: unknown;
    /** What the field held right after Apply; a different value now means the editor changed it since. */
    appliedValue: unknown;
    /** The field's name, for the "Replace your changes?" question. */
    fieldName?: string;
}

export type ApplyResult =
    | { applied: true; previousValue: unknown; appliedValue: unknown }
    | { applied: false; reason: "cancelled" }
    | { applied: false; reason: "refused"; message: string };

export type UndoResult =
    { undone: true } | { undone: false; reason: "cancelled" } | { undone: false; reason: "refused"; message: string };

/** The field's value to place inside the top-level value, as Umbraco.AI's value endpoint wants it. */
export interface PlaceValueRequest {
    host: UmbElement;
    workspace: DocumentContext;
    place: CheckSummaryPlace;
    /** The top-level value, read fresh from the open page. */
    rootValue: unknown;
    path: Array<{ propertyAlias: string; elementKey: string }>;
    propertyAlias: string;
    value: unknown;
}

export interface ValueChange {
    path: string;
    value: unknown;
    culture?: string;
    segment?: string;
}

/**
 * The two Umbraco.AI steps Apply uses, the same as the Copilot's set-value tool. A seam so a spec
 * can stand in for Umbraco.AI, which the package only loads when it is installed.
 */
export interface SuggestionApplyTools {
    /** The top-level value with the field's value placed in it. Throws with a message when it can't. */
    placeValue(request: PlaceValueRequest): Promise<unknown>;
    /** Stages the top-level value in the open page. The adapter refuses a field the editor can't edit. */
    applyValueChange(workspace: unknown, change: ValueChange): Promise<{ success: boolean; error?: string }>;
}

/** Umbraco.AI's package, loaded at the moment of Apply so a site without it never loads it. */
const umbracoAiModule = "@umbraco-ai/core";

/** Document workspace members the property value endpoint's request needs; the context type lacks some. */
interface WorkspaceMetadata {
    getContentTypeUnique?: () => string | undefined;
    getName?: () => string | undefined;
}

/** The endpoint's path: property aliases at even places, `{ blockKey }` for each block between them. */
function operationPath(request: PlaceValueRequest) {
    const path: Array<string | { blockKey: string }> = [];
    for (const step of request.path) path.push(step.propertyAlias, { blockKey: step.elementKey });
    path.push(request.propertyAlias);
    return path;
}

/**
 * The value endpoint's request body. The variant is the field's own, and the document's variants list names
 * only that one: Umbraco.AI takes the variants list as the variants the page has open, and its adapter stages
 * the change on the variant named in `variant`, so a split view with both languages open must not make the
 * two disagree.
 */
export function placeValueRequestBody(request: PlaceValueRequest) {
    const workspace = request.workspace as unknown as WorkspaceMetadata;
    const culture = request.place.culture ?? null;
    const segment = request.place.segment ?? null;
    const empty = request.value === null || request.value === undefined;

    return {
        path: operationPath(request),
        operation: empty ? "ClearValue" : "SetValue",
        args: empty ? undefined : { value: request.value },
        rootValue: request.rootValue,
        documentMetadata: {
            contentTypeKey: workspace.getContentTypeUnique?.() ?? "",
            variants: [{ culture, segment }],
            isVariant: culture !== null,
            isSegmented: segment !== null,
            name: workspace.getName?.(),
        },
        variant: { culture, segment, isInvariant: culture === null && segment === null },
    };
}

async function placeWithUmbracoAi(request: PlaceValueRequest): Promise<unknown> {
    const { PropertyValueOperationsService } = (await import(
        /* @vite-ignore */ umbracoAiModule
    )) as typeof import("@umbraco-ai/core");
    const body = placeValueRequestBody(request);
    // The generated request can't model the path's mixed segments, so the body is cast, as the Copilot does.
    const { data, error } = await tryExecute(
        request.host,
        PropertyValueOperationsService.invoke({ body: body as unknown as PropertyValueOperationRequestModel }),
    );
    if (error || !data?.success) throw new Error(data?.error?.message ?? (error instanceof Error ? error.message : ""));
    return data.newRootValue;
}

/** Umbraco.AI's own tools: its value endpoint, then its document adapter. */
export const umbracoAiApplyTools: SuggestionApplyTools = {
    placeValue: placeWithUmbracoAi,
    async applyValueChange(workspace, change) {
        const { UaiDocumentAdapter } = (await import(
            /* @vite-ignore */ umbracoAiModule
        )) as typeof import("@umbraco-ai/core");
        return (await new UaiDocumentAdapter().applyValueChange?.(workspace, change)) ?? { success: false };
    },
};

/** Rich Text and block values can arrive as JSON text, so a string that parses is compared as what it holds. */
function parsed(value: unknown): unknown {
    if (typeof value !== "string") return value;
    try {
        return JSON.parse(value);
    } catch {
        return value;
    }
}

function matchesBasis(current: unknown, basedOn: unknown) {
    if (isEmptyValue(current) && isEmptyValue(basedOn)) return true;
    return sameValue(current, basedOn) || sameValue(parsed(current), parsed(basedOn));
}

function topAliasOf(place: CheckSummaryPlace) {
    return place.path[0]?.propertyAlias ?? place.propertyAlias;
}

/** The top-level value and the field's own value in the open page, read now. */
async function readField(workspace: DocumentContext, place: CheckSummaryPlace) {
    const variantId = await topVariantOf(workspace, place);
    const rootValue = workspace.getPropertyValue(topAliasOf(place), variantId);
    return { rootValue, variantId, fieldValue: valueAt(rootValue, place.path, place.propertyAlias) };
}

type WriteResult = { ok: true; previousValue: unknown; appliedValue: unknown } | { ok: false; message: string };

/** Places the value in the page's fresh top-level value and stages it. */
async function writeField(
    host: UmbElement,
    place: CheckSummaryPlace,
    value: unknown,
    tools: SuggestionApplyTools,
): Promise<WriteResult> {
    const localize = new UmbLocalizationController(host);
    try {
        const workspace = await host.getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT);
        if (!workspace) return { ok: false, message: localize.term("contentChecksSuggest_applyFailed") };

        const { rootValue, variantId, fieldValue } = await readField(workspace, place);
        const newRoot = await tools.placeValue({
            host,
            workspace,
            place,
            rootValue,
            path: place.path.map((step) => ({ propertyAlias: step.propertyAlias, elementKey: step.elementKey })),
            propertyAlias: place.propertyAlias,
            value,
        });
        const staged = await tools.applyValueChange(workspace, {
            path: topAliasOf(place),
            value: newRoot,
            culture: variantId.culture ?? undefined,
            segment: variantId.segment ?? undefined,
        });
        if (!staged.success) {
            return { ok: false, message: staged.error || localize.term("contentChecksSuggest_applyFailed") };
        }
        // Read back what the page holds now, so Undo can tell a later edit from what Apply left.
        return { ok: true, previousValue: fieldValue, appliedValue: (await readField(workspace, place)).fieldValue };
    } catch (error) {
        // Placing failed (the endpoint refused, or Umbraco.AI isn't there): the editor reads why.
        console.warn("Content Checks: the suggestion could not be placed.", error);
        const reason = error instanceof Error ? error.message : "";
        return { ok: false, message: reason || localize.term("contentChecksSuggest_applyFailed") };
    } finally {
        localize.destroy();
    }
}

/**
 * Asks before replacing what the editor typed. Resolves false when they cancel. The body is HTML (the
 * confirm renders a string as HTML), so the field's name is escaped and shown in bold.
 */
async function confirmReplace(host: UmbElement, action: "apply" | "undo", fieldName?: string): Promise<boolean> {
    const localize = new UmbLocalizationController(host);
    try {
        const body = action === "apply" ? "replaceBody" : "undoReplaceBody";
        await umbConfirmModal(host, {
            headline: localize.term("contentChecksSuggest_replaceHeadline"),
            content: localize.term(
                fieldName ? `contentChecksSuggest_${body}` : `contentChecksSuggest_${body}Unnamed`,
                fieldName ? escapeHTML(fieldName) : "",
            ),
            color: "danger",
            confirmLabel: localize.term("contentChecksActions_replace"),
        });
        return true;
    } catch {
        // Cancelling the confirm rejects it.
        return false;
    } finally {
        localize.destroy();
    }
}

/**
 * Puts a suggestion into the open page without saving it. Reads the top-level value fresh, asks first when
 * the field changed since the suggestion was written, then places the value (other unsaved edits in the same
 * block list stay) and stages it. A refusal comes back as a message for the modal to show.
 */
export async function applySuggestion(
    host: UmbElement,
    request: ApplySuggestionRequest,
    tools: SuggestionApplyTools = umbracoAiApplyTools,
): Promise<ApplyResult> {
    const workspace = await host.getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT);
    if (workspace) {
        const { fieldValue } = await readField(workspace, request.place);
        if (!matchesBasis(fieldValue, request.basedOn) && !(await confirmReplace(host, "apply", request.fieldName))) {
            return { applied: false, reason: "cancelled" };
        }
    }
    const written = await writeField(host, request.place, request.value, tools);
    return written.ok
        ? { applied: true, previousValue: written.previousValue, appliedValue: written.appliedValue }
        : { applied: false, reason: "refused", message: written.message };
}

/**
 * Puts the field's value from before Apply back, the same way Apply placed it. Asks first when the
 * field changed since Apply, as Apply does.
 */
export async function undoSuggestion(
    host: UmbElement,
    request: UndoSuggestionRequest,
    tools: SuggestionApplyTools = umbracoAiApplyTools,
): Promise<UndoResult> {
    const workspace = await host.getContext(UMB_DOCUMENT_WORKSPACE_CONTEXT);
    if (workspace) {
        const { fieldValue } = await readField(workspace, request.place);
        if (
            !matchesBasis(fieldValue, request.appliedValue) &&
            !(await confirmReplace(host, "undo", request.fieldName))
        ) {
            return { undone: false, reason: "cancelled" };
        }
    }
    const written = await writeField(host, request.place, request.previousValue ?? null, tools);
    return written.ok ? { undone: true } : { undone: false, reason: "refused", message: written.message };
}
