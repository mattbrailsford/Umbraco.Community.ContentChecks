import { customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import type { UmbModalManagerContext } from "@umbraco-cms/backoffice/modal";

/*
 * Fakes for the Suggest a fix specs. The shapes below are the seams those specs assume; they are
 * written out here, not imported, so this file compiles before the suggestion modules exist.
 * When the real types land, point these at them and keep the specs as they are.
 */

/** A test element that contexts attach to. */
@customElement("cc-test-suggest-host")
export class SuggestTestHostElement extends UmbLitElement {}

/** One block on the way to a field: the block property and the block's key. */
export interface FakePathStep {
    propertyAlias: string;
    elementKey: string;
}

/** The `POST suggestion` body (SPEC.md, Endpoints). */
export interface FakeSuggestFixRequest {
    contentKey: string;
    culture: string | null;
    segment: string | null;
    propertyAlias: string;
    path: FakePathStep[];
    rootValue: unknown;
    earlierSuggestions: string[];
}

/** The `POST suggestion` 200 response (SPEC.md, Endpoints). */
export interface FakeSuggestFixResponse {
    status: "Suggested" | "Declined" | "NoPassingValue" | "NothingToFix";
    value: unknown | null;
    basedOn: unknown | null;
    displayValue: string | null;
    fixed: string[];
    stillOpen: string[];
    notReChecked: string[];
    reason: string | null;
}

/** What the repository gives back: the outcome, or the failed response's status (and Retry-After). */
export interface FakeSuggestionResult {
    data?: FakeSuggestFixResponse;
    error?: { status: number; retryAfterSeconds?: number; category?: string };
}

export const suggested = (overrides: Partial<FakeSuggestFixResponse> = {}): FakeSuggestFixResponse => ({
    status: "Suggested",
    value: "A new description",
    basedOn: "An old description",
    displayValue: "A new description",
    fixed: ["Shorten the search description to 160 characters"],
    stillOpen: [],
    notReChecked: [],
    reason: null,
    ...overrides,
});

/** Stands in for `suggestion.repository.ts`: records each request and answers when the test says. */
export class FakeSuggestionRepository {
    readonly requests: FakeSuggestFixRequest[] = [];
    readonly signals: AbortSignal[] = [];
    #pending: Array<(result: FakeSuggestionResult) => void> = [];
    #early: FakeSuggestionResult[] = [];

    suggest(request: FakeSuggestFixRequest, signal?: AbortSignal): Promise<FakeSuggestionResult> {
        this.requests.push(request);
        if (signal) this.signals.push(signal);
        const early = this.#early.shift();
        if (early) return Promise.resolve(early);
        return new Promise((resolve) => this.#pending.push(resolve));
    }

    /** Answers the oldest open request; an answer given before the request is sent waits for it. */
    respond(result: FakeSuggestionResult) {
        const pending = this.#pending.shift();
        if (pending) pending(result);
        else this.#early.push(result);
    }
}

/** Stands in for the modal's `modalContext`: counts how it was closed. */
export class FakeModalContext {
    submitted = 0;
    rejected = 0;
    value: unknown;
    submit() {
        this.submitted++;
    }
    reject() {
        this.rejected++;
    }
    setValue(value: unknown) {
        this.value = value;
    }
    updateValue(value: unknown) {
        this.value = value;
    }
}

interface FakeBlock {
    key: string;
    values: Array<{ alias: string; value: unknown }>;
}

interface FakeBlockValue {
    contentData: FakeBlock[];
}

/** A Block List value with the given blocks, the shape the document holds. */
export const blockList = (...blocks: FakeBlock[]): FakeBlockValue => ({ contentData: blocks });

function propertyOf(block: FakeBlock, alias: string) {
    return block.values.find((v) => v.alias === alias);
}

function blockAt(root: unknown, path: FakePathStep[]): FakeBlock | undefined {
    let current = root as FakeBlockValue | undefined;
    let block: FakeBlock | undefined;
    path.forEach((step, index) => {
        block = current?.contentData.find((b) => b.key === step.elementKey);
        const next = path[index + 1];
        if (block && next) current = propertyOf(block, next.propertyAlias)?.value as FakeBlockValue | undefined;
    });
    return block;
}

/** The field's value inside a top-level value: the value itself on the page, else the block's property. */
export function valueAt(root: unknown, path: FakePathStep[], propertyAlias: string): unknown {
    if (path.length === 0) return root;
    const block = blockAt(root, path);
    return block ? propertyOf(block, propertyAlias)?.value : undefined;
}

/**
 * Stands in for the two Umbraco.AI tools Apply uses: `PropertyValueOperationsService` (places the
 * field's value in a top-level value) and `UaiDocumentAdapter.applyValueChange` (stages it in the
 * open page). `refuseWith` makes the adapter refuse, as it does for a field the editor can't edit.
 */
export class FakeSuggestionApplyTools {
    refuseWith?: string;
    /** When set, placing waits for it: a spec holds Apply (or Undo) in flight. */
    hold?: Promise<void>;
    placeCalls = 0;
    /** Every change staged in the page, in order. */
    changes: Array<{ path: string; value: unknown; culture?: string; segment?: string }> = [];
    /** Every top-level value placeValue was given. */
    rootValues: unknown[] = [];

    async placeValue(request: {
        rootValue: unknown;
        path: FakePathStep[];
        propertyAlias: string;
        value: unknown;
    }): Promise<unknown> {
        this.placeCalls++;
        this.rootValues.push(request.rootValue);
        await this.hold;
        if (request.path.length === 0) return request.value;
        const root = structuredClone(request.rootValue);
        const block = blockAt(root, request.path);
        const property = block ? propertyOf(block, request.propertyAlias) : undefined;
        if (property) property.value = request.value;
        return root;
    }

    async applyValueChange(
        workspaceContext: unknown,
        change: { path: string; value: unknown; culture?: string; segment?: string },
    ): Promise<{ success: boolean; error?: string }> {
        this.changes.push(change);
        if (this.refuseWith) return { success: false, error: this.refuseWith };
        await (workspaceContext as FakeDocumentWorkspace).setPropertyValue(change.path, change.value);
        return { success: true };
    }
}

/**
 * The open page, as the document workspace context: each property's value in the editor and the
 * value last saved. The variant id is ignored unless a property is given a language with `storeOn`.
 */
export class FakeDocumentWorkspace extends UmbContextBase {
    #open = new Map<string, unknown>();
    #saved = new Map<string, unknown>();
    #unique: string;
    #storedFor = new Map<string, string | null>();

    constructor(host: UmbControllerHost, unique = "doc-1") {
        super(host, UMB_DOCUMENT_WORKSPACE_CONTEXT);
        this.#unique = unique;
    }

    getEntityType = () => "document";

    getUnique() {
        return this.#unique;
    }

    /** Sets a property's value in the open page and, unless `saved` is given, the saved one too. */
    setValues(alias: string, open: unknown, saved: unknown = open) {
        this.#open.set(alias, structuredClone(open));
        this.#saved.set(alias, structuredClone(saved));
    }

    /**
     * Stores a property on one language only (null: the invariant variant), as the CMS does; others read
     * undefined. The content type structure reports the property as varying by culture when a language is given.
     */
    storeOn(alias: string, culture: string | null) {
        this.#storedFor.set(alias, culture);
    }

    /** The content type structure: only a property given a variant with `storeOn` is known to it. */
    readonly structure = {
        getVariesByCulture: () => true,
        getVariesBySegment: () => false,
        getPropertyStructureByAlias: async (alias: string) =>
            this.#storedFor.has(alias)
                ? { variesByCulture: this.#storedFor.get(alias) !== null, variesBySegment: false }
                : undefined,
    };

    getPropertyValue<ReturnType = unknown>(
        alias: string,
        variantId?: { culture: string | null },
    ): ReturnType | undefined {
        if (this.#storedFor.has(alias) && this.#storedFor.get(alias) !== (variantId?.culture ?? null)) return undefined;
        return this.#open.get(alias) as ReturnType | undefined;
    }

    async setPropertyValue(alias: string, value: unknown) {
        this.#open.set(alias, value);
    }

    getPersistedData() {
        return {
            unique: this.#unique,
            values: Array.from(this.#saved, ([alias, value]) => ({ alias, culture: null, segment: null, value })),
        };
    }
}

/** The modals open right now in a modal manager. */
export function openModals(manager: UmbModalManagerContext) {
    let modals: Array<{ data?: unknown; reject: () => void; submit: () => void }> = [];
    manager.modals.subscribe((value) => (modals = value)).unsubscribe();
    return modals;
}
