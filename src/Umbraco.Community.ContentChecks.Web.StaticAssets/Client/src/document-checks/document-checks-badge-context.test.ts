import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { CcDocumentChecksBadgeWorkspaceContext } from "./document-checks-badge.workspace-context.js";
import type { CheckSummary } from "./document-checks-summary.types.js";

@customElement("cc-test-badge-host")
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
    return {
        pending,
        read: () => new Promise<{ data?: CheckSummary }>((resolve) => pending.push((s) => resolve({ data: s }))),
    };
}

/** The context with its data source replaced, the way a test (not Umbraco) can. */
function contextWith(host: UmbControllerHost, source: ReturnType<typeof controlledSource>) {
    class TestContext extends CcDocumentChecksBadgeWorkspaceContext {
        protected override _createDataSource() {
            return source;
        }
    }
    return new TestContext(host);
}

async function open(source: ReturnType<typeof controlledSource>, unique: string | undefined) {
    const host = await fixture<TestHostElement>(html`<cc-test-badge-host></cc-test-badge-host>`);
    const document = new FakeDocumentContext(host);
    const context = contextWith(host, source);
    document.setUnique(unique);
    return { context, document };
}

const statusOf = (context: CcDocumentChecksBadgeWorkspaceContext) =>
    new Promise<string>((resolve) => {
        const sub = context.status.subscribe((value) => {
            resolve(value);
            queueMicrotask(() => sub.unsubscribe());
        });
    });

describe("VIEW-3: the badge context behind the Checks view", () => {
    describe("constructed the way Umbraco does", () => {
        it("takes its own data source even when Umbraco passes extra constructor arguments", async () => {
            const host = await fixture<TestHostElement>(html`<cc-test-badge-host></cc-test-badge-host>`);
            const document = new FakeDocumentContext(host);
            const UmbracoStyle = CcDocumentChecksBadgeWorkspaceContext as unknown as new (
                ...args: unknown[]
            ) => CcDocumentChecksBadgeWorkspaceContext;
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

    describe("starting a run (Check now)", () => {
        it("is running at once, before the start request has answered", async () => {
            const source = controlledSource();
            const host = await fixture<TestHostElement>(html`<cc-test-badge-host></cc-test-badge-host>`);
            const document = new FakeDocumentContext(host);
            // A start request and a hub that never answer: the slowest a server can be.
            class SlowStartContext extends CcDocumentChecksBadgeWorkspaceContext {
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
});
