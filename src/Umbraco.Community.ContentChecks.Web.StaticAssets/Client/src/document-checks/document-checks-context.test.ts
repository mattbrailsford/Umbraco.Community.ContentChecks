import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { CcDocumentChecksWorkspaceContext } from "./document-checks.workspace-context.js";
import type { CheckSummary, CheckSummaryPlace } from "./document-checks-summary.types.js";

@customElement("cc-test-checks-host")
class TestHostElement extends UmbLitElement {}

class FakeDocumentContext extends UmbContextBase {
    #unique = new UmbBasicState<string | undefined>(undefined);
    unique = this.#unique.asObservable();
    setUnique(value: string | undefined) {
        this.#unique.setValue(value);
    }
    #persisted = new UmbBasicState<unknown>({});
    persistedData = this.#persisted.asObservable();
    save() {
        this.#persisted.setValue({});
    }
    #variant = new UmbBasicState<{ culture: string | null; segment: string | null } | undefined>(undefined);
    splitView = { firstActiveVariantInfo: this.#variant.asObservable() };
    setVariant(culture: string | null, segment: string | null = null) {
        this.#variant.setValue({ culture, segment });
    }
    #variesByCulture = new UmbBasicState<boolean | undefined>(false);
    variesByCulture = this.#variesByCulture.asObservable();
    setVariesByCulture(value: boolean | undefined) {
        this.#variesByCulture.setValue(value);
    }
    view = { hints: { removeOne: () => {}, addOne: () => {} } };
    constructor(host: UmbControllerHost) {
        super(host, UMB_DOCUMENT_WORKSPACE_CONTEXT);
    }
    getEntityType = () => "document";
}

const summary = (passedCount: number): CheckSummary => ({
    state: "Checked",
    isStale: false,
    mustFix: [],
    suggestions: [],
    passedCount,
    notEvaluatedCount: 0,
    skippedCount: 0,
    skippedMandatoryCount: 0,
    blocksPublish: false,
    blocksPublishFromSkipped: false,
    blocksPublishFromNotEvaluated: false,
    canRun: true,
    totalCount: passedCount,
});

/** A data source whose reads finish when the test says so. */
function controlledSource() {
    const pending: Array<(summary: CheckSummary | undefined) => void> = [];
    const calls: Array<{ culture?: string }> = [];
    return {
        pending,
        calls,
        read: (_contentKey: string, culture?: string) => {
            calls.push({ culture });
            return new Promise<{ data?: CheckSummary }>((resolve) => pending.push((s) => resolve({ data: s })));
        },
    };
}

/** The context with its data source replaced, the way a test (not Umbraco) can. */
function contextWith(host: UmbControllerHost, source: ReturnType<typeof controlledSource>) {
    class TestContext extends CcDocumentChecksWorkspaceContext {
        protected override _createDataSource() {
            return source;
        }
    }
    return new TestContext(host);
}

async function open(source: ReturnType<typeof controlledSource>, unique: string | undefined, variesByCulture = false) {
    const host = await fixture<TestHostElement>(html`<cc-test-checks-host></cc-test-checks-host>`);
    const document = new FakeDocumentContext(host);
    document.setVariesByCulture(variesByCulture);
    const context = contextWith(host, source);
    document.setUnique(unique);
    return { context, document };
}

const place: CheckSummaryPlace = { propertyAlias: "metaDescription", path: [], canSuggest: true };

const appliedCount = (context: CcDocumentChecksWorkspaceContext) =>
    new Promise<number>((resolve) => {
        const sub = context.applied.subscribe((value) => {
            resolve(value.size);
            queueMicrotask(() => sub.unsubscribe());
        });
    });

const statusOf = (context: CcDocumentChecksWorkspaceContext) =>
    new Promise<string>((resolve) => {
        const sub = context.status.subscribe((value) => {
            resolve(value);
            queueMicrotask(() => sub.unsubscribe());
        });
    });

describe("VIEW-3: the document checks context behind the Checks view", () => {
    describe("constructed the way Umbraco does", () => {
        it("takes its own data source even when Umbraco passes extra constructor arguments", async () => {
            const host = await fixture<TestHostElement>(html`<cc-test-checks-host></cc-test-checks-host>`);
            const document = new FakeDocumentContext(host);
            const UmbracoStyle = CcDocumentChecksWorkspaceContext as unknown as new (
                ...args: unknown[]
            ) => CcDocumentChecksWorkspaceContext;
            const context = new UmbracoStyle(host, { manifest: "extra" }, 42);
            document.setUnique("doc-1");
            // The real data source answers (the request fails in a test, so "failed"); it must not throw
            // because an extra argument took its place.
            await waitUntil(async () => (await statusOf(context)) !== "loading");
            expect(await statusOf(context)).to.equal("failed");
        });
    });

    describe("a refresh overtaken by a newer refresh", () => {
        it("still returns the newest summary, not undefined", async () => {
            const source = controlledSource();
            const { context } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);

            const older = context.refresh();
            const newer = context.refresh();
            await waitUntil(() => source.pending.length === 3);
            source.pending[1](summary(1));
            source.pending[2](summary(2));

            expect((await older)?.passedCount).to.equal(2);
            expect((await newer)?.passedCount).to.equal(2);
        });
    });

    describe("a document with no content key (a new, unsaved document)", () => {
        it("settles to failed instead of staying on loading", async () => {
            const source = controlledSource();
            const { context } = await open(source, undefined);
            await waitUntil(async () => (await statusOf(context)) !== "loading");
            expect(await statusOf(context)).to.equal("failed");
        });
    });

    describe("Try again after a failed load", () => {
        it("goes back to loading while the new read runs", async () => {
            const source = controlledSource();
            const { context } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);
            source.pending[0](undefined);
            await waitUntil(async () => (await statusOf(context)) === "failed");

            void context.refresh();
            expect(await statusOf(context)).to.equal("loading");
        });
    });

    describe("saving the document", () => {
        it("does not read the summary again just because the document loaded", async () => {
            const source = controlledSource();
            const { context } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);
            source.pending[0](summary(1));
            await waitUntil(async () => (await statusOf(context)) === "loaded");
            expect(source.pending.length).to.equal(1);
        });

        it("reads the summary again, so 'changed since' can show", async () => {
            const source = controlledSource();
            const { context, document } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);
            source.pending[0](summary(1));
            await waitUntil(async () => (await statusOf(context)) === "loaded");
            document.save();
            await waitUntil(() => source.pending.length === 2);
        });

        it("reads the summary for a new document once its first save lands", async () => {
            const source = controlledSource();
            const { context, document } = await open(source, undefined);
            await waitUntil(async () => (await statusOf(context)) === "failed");
            document.setUnique("doc-1");
            await waitUntil(() => source.pending.length === 1);
            source.pending[0](undefined);
            await waitUntil(async () => (await statusOf(context)) === "failed");
            document.save();
            await waitUntil(() => source.pending.length === 2);
        });
    });

    describe("a document that varies by culture", () => {
        it("makes no read until the active variant is known, then exactly one, with its culture", async () => {
            const source = controlledSource();
            const { document } = await open(source, "doc-1", true);
            expect(source.calls.length).to.equal(0);

            document.setVariant("da-DK");
            await waitUntil(() => source.calls.length >= 1);

            expect(source.calls).to.deep.equal([{ culture: "da-DK" }]);
        });

        it("stays on loading while it waits for the variant", async () => {
            const source = controlledSource();
            const { context } = await open(source, "doc-1", true);
            expect(await statusOf(context)).to.equal("loading");
        });

        it("reads the summary for the active variant's culture, and never sends its segment", async () => {
            const source = controlledSource();
            const { document } = await open(source, "doc-1", true);

            document.setVariant("da-DK", "mobile");
            await waitUntil(() => source.pending.length === 1);

            expect(source.calls[0]).to.deep.equal({ culture: "da-DK" });
        });

        it("reads again when the active variant changes", async () => {
            const source = controlledSource();
            const { document } = await open(source, "doc-1", true);
            document.setVariant("en-US");
            await waitUntil(() => source.pending.length === 1);

            document.setVariant("da-DK");
            await waitUntil(() => source.pending.length === 2);

            expect(source.calls[1].culture).to.equal("da-DK");
        });

        it("sends no culture for an invariant document, and does not wait for a variant", async () => {
            const source = controlledSource();
            const { document } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);
            document.setVariant(null);

            expect(source.calls[0]).to.deep.equal({ culture: undefined });
            expect(source.pending.length).to.equal(1);
        });
    });

    describe("starting a run (Check now)", () => {
        it("is running at once, before the start request has answered", async () => {
            const source = controlledSource();
            const host = await fixture<TestHostElement>(html`<cc-test-checks-host></cc-test-checks-host>`);
            const document = new FakeDocumentContext(host);
            // A start request and a hub that never answer: the slowest a server can be.
            class SlowStartContext extends CcDocumentChecksWorkspaceContext {
                protected override _createDataSource() {
                    return source;
                }
                protected override _createRunDeps() {
                    return {
                        startRun: () => new Promise<string | undefined>(() => {}),
                        createHub: async () => undefined,
                    };
                }
            }
            const context = new SlowStartContext(host);
            document.setUnique("doc-1");
            await waitUntil(() => source.pending.length === 1);

            void context.startRun();

            const isRunning = await new Promise<boolean>((resolve) => {
                const sub = context.isRunning.subscribe((value) => {
                    resolve(value);
                    queueMicrotask(() => sub.unsubscribe());
                });
            });
            expect(isRunning).to.equal(true);
        });
    });

    describe("an applied suggestion", () => {
        async function openWithApplied() {
            const source = controlledSource();
            const { context, document } = await open(source, "doc-1");
            await waitUntil(() => source.pending.length === 1);
            source.pending[0](summary(1));
            await waitUntil(async () => (await statusOf(context)) === "loaded");
            context.markApplied(place, "An old description", "A new description");
            expect(await appliedCount(context)).to.equal(1);
            return { context, document, source };
        }

        it("is remembered with the value from before", async () => {
            const { context } = await openWithApplied();
            expect(context.getApplied(place)?.previousValue).to.equal("An old description");
        });

        it("is remembered with the value Apply left", async () => {
            const { context } = await openWithApplied();
            expect(context.getApplied(place)?.appliedValue).to.equal("A new description");
        });

        it("is forgotten when the page is saved", async () => {
            const { context, document } = await openWithApplied();
            document.save();
            expect(await appliedCount(context)).to.equal(0);
        });

        it("is forgotten when the editor opens another page", async () => {
            const { context, document } = await openWithApplied();
            document.setUnique("doc-2");
            expect(await appliedCount(context)).to.equal(0);
        });

        it("is forgotten when the checks run again", async () => {
            const { context } = await openWithApplied();
            void context.startRun();
            expect(await appliedCount(context)).to.equal(0);
        });
    });
});
