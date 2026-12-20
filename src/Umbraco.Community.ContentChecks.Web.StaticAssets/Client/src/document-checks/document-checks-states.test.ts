import { aTimeout, expect, fixture, html, waitUntil } from "@open-wc/testing";
import { customElement } from "@umbraco-cms/backoffice/external/lit";
import { UmbContextBase } from "@umbraco-cms/backoffice/class-api";
import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { UMB_DOCUMENT_WORKSPACE_CONTEXT } from "@umbraco-cms/backoffice/document";
import { UMB_ENTITY_CONTEXT } from "@umbraco-cms/backoffice/entity";
import { UMB_CURRENT_USER_CONTEXT } from "@umbraco-cms/backoffice/current-user";
import { UmbLitElement } from "@umbraco-cms/backoffice/lit-element";
import { UMB_NOTIFICATION_CONTEXT } from "@umbraco-cms/backoffice/notification";
import { UmbBasicState } from "@umbraco-cms/backoffice/observable-api";
import { CcDocumentChecksWorkspaceContext, type CheckSummaryStatus } from "./document-checks.workspace-context.js";
import type { CcCheckSummaryServerDataSource } from "./document-checks-summary.server.data-source.js";
import { CcCheckRun, type RunDeps, type RunHub } from "./document-checks-run.js";
import type { CheckSummary, CheckSummaryItem, CheckSummaryPlace } from "./document-checks-summary.types.js";
import "./document-checks-workspace-view.element.js";
import type { CcDocumentChecksWorkspaceViewElement } from "./document-checks-workspace-view.element.js";
import type { CcChecksFootElement } from "./components/checks-foot.element.js";
import type { CcChecksStatusCardElement } from "./components/checks-status-card.element.js";
import { UmbModalManagerContext } from "@umbraco-cms/backoffice/modal";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { documentChecksManifests } from "./manifests.js";
import type { SuggestionApplyTools } from "./suggestions/apply-suggestion.js";
import { expectNone } from "../test-utils/expect-none.js";
import { findButton } from "../test-utils/find-button.js";
import { loadTranslations } from "../test-utils/load-translations.js";
import { openModals } from "../test-utils/suggest-fix-fakes.js";

@customElement("cc-test-states-host")
class TestHostElement extends UmbLitElement {}

class FakeEntityContext extends UmbContextBase {
    unique = new UmbBasicState<string | undefined>("doc-1").asObservable();
    constructor(host: UmbControllerHost) {
        super(host, UMB_ENTITY_CONTEXT);
    }
}

class FakeCurrentUserContext extends UmbContextBase {
    currentUser;
    constructor(host: UmbControllerHost, allowedSections: string[]) {
        super(host, UMB_CURRENT_USER_CONTEXT);
        this.currentUser = new UmbBasicState({ allowedSections }).asObservable();
    }
}

class FakeDocumentContext extends UmbContextBase {
    #data = new UmbBasicState<unknown>({});
    data = this.#data.asObservable();
    persistedData = this.#data.asObservable();
    unique = new UmbBasicState<string | undefined>("doc-1").asObservable();
    #variant = new UmbBasicState<{ culture: string | null; segment: string | null } | undefined>(undefined);
    splitView = { firstActiveVariantInfo: this.#variant.asObservable() };
    setCulture(culture: string) {
        this.#variant.setValue({ culture, segment: null });
    }
    variesByCulture = new UmbBasicState<boolean | undefined>(false).asObservable();
    view = { hints: { removeOne: () => {}, addOne: () => {} } };
    #isNew = new UmbBasicState<boolean | undefined>(false);
    isNew = this.#isNew.asObservable();
    hasUnsavedChanges = false;
    constructor(host: UmbControllerHost) {
        super(host, UMB_DOCUMENT_WORKSPACE_CONTEXT);
    }
    setIsNew(value: boolean) {
        this.#isNew.setValue(value);
    }
    getEntityType = () => "document";
    getHasUnpersistedChanges = () => this.hasUnsavedChanges;
    getPropertyValue = () => undefined;
    /** An edit (or a save): the observables fire again and the view asks again. */
    touch() {
        this.#data.setValue({});
    }
}

class FakeNotificationContext extends UmbContextBase {
    toasts: Array<{ color: string; message: string }> = [];
    constructor(host: UmbControllerHost) {
        super(host, UMB_NOTIFICATION_CONTEXT);
    }
    peek(color: string, options: { data: { message: string } }) {
        this.toasts.push({ color, message: options.data.message });
    }
}

class FakeHub implements RunHub {
    handlers = new Map<string, (...args: never[]) => void>();
    invocations: unknown[][] = [];
    stopCount = 0;
    #onclose?: () => void;
    #onreconnected?: () => void;
    on(event: string, handler: (...args: never[]) => void) {
        this.handlers.set(event, handler);
    }
    onclose(handler: () => void) {
        this.#onclose = handler;
    }
    onreconnected(handler: () => void) {
        this.#onreconnected = handler;
    }
    async start() {}
    async invoke(...args: unknown[]) {
        this.invocations.push(args);
    }
    async stop() {
        this.stopCount++;
    }
    emit(event: string, payload: unknown) {
        (this.handlers.get(event) as (payload: unknown) => void)(payload);
    }
    drop() {
        this.#onclose?.();
    }
    reconnect() {
        this.#onreconnected?.();
    }
}

/** The context with its data source and run deps replaced, the way a test (not Umbraco) can. */
function contextWith(host: UmbControllerHost, source: Pick<CcCheckSummaryServerDataSource, "read">, deps?: RunDeps) {
    class TestContext extends CcDocumentChecksWorkspaceContext {
        protected override _createDataSource() {
            return source;
        }
        protected override _createRunDeps() {
            return deps ?? super._createRunDeps();
        }
    }
    return new TestContext(host);
}

const item = (key: string): CheckSummaryItem => ({
    key,
    instruction: `Fix ${key}`,
    where: ["SEO"],
    places: [{ propertyAlias: "x", path: [] }],
    isWholePage: false,
});

const summaryOf = (overrides: Partial<CheckSummary> = {}): CheckSummary => ({
    state: "Checked",
    checkedAtUtc: new Date().toISOString(),
    isStale: false,
    mustFix: [],
    suggestions: [],
    passedCount: 0,
    notEvaluatedCount: 0,
    skippedCount: 0,
    skippedMandatoryCount: 0,
    blocksPublish: false,
    blocksPublishFromSkipped: false,
    blocksPublishFromNotEvaluated: false,
    canRun: true,
    totalCount: 0,
    ...overrides,
});

const withFailures = (overrides: Partial<CheckSummary> = {}) =>
    summaryOf({ mustFix: [item("a")], suggestions: [item("b")], passedCount: 5, totalCount: 7, ...overrides });

async function open(
    summary: CheckSummary | undefined,
    status: CheckSummaryStatus = "loaded",
    allowedSections?: string[],
) {
    const host = await fixture<TestHostElement>(html`<cc-test-states-host></cc-test-states-host>`);
    if (allowedSections) new FakeCurrentUserContext(host, allowedSections);
    new FakeEntityContext(host);
    const document = new FakeDocumentContext(host);
    const notifications = new FakeNotificationContext(host);

    let reads = 0;
    let current = summary;
    const source = {
        read: async () => {
            reads++;
            return status === "failed" || !current ? { error: new Error("no") } : { data: current };
        },
    };
    const hub = new FakeHub();
    let startResult: string | undefined = "run-1";
    const deps: RunDeps = { startRun: async () => startResult, createHub: async () => hub };
    const badge = contextWith(host, source, deps);

    const view = mountView(host);
    await waitUntil(() => view.shadowRoot!.querySelector("cc-checks-status-card"));
    await view.updateComplete;
    return {
        host,
        view,
        badge,
        document,
        notifications,
        hub,
        mountView: () => mountView(host),
        /** What the next read of the summary returns. */
        setSummary: (next: CheckSummary) => (current = next),
        /** How many times the summary was read again after opening. */
        reloads: () => reads - 1,
        failStart: () => (startResult = undefined),
    };
}

function mountView(host: HTMLElement) {
    const view = window.document.createElement(
        "cc-document-checks-workspace-view",
    ) as CcDocumentChecksWorkspaceViewElement;
    host.appendChild(view);
    return view;
}

const cardOf = (view: CcDocumentChecksWorkspaceViewElement) =>
    view.shadowRoot!.querySelector<CcChecksStatusCardElement>("cc-checks-status-card")!;
const text = (el: Element, selector: string) =>
    el.shadowRoot!.querySelector(selector)!.textContent!.replace(/\s+/g, " ").trim();
const buttonOf = (view: CcDocumentChecksWorkspaceViewElement) => cardOf(view).shadowRoot!.querySelector("uui-button")!;
const panelsOf = (view: CcDocumentChecksWorkspaceViewElement) => [
    ...view.shadowRoot!.querySelectorAll("cc-checks-panel"),
];
const rowsShown = (view: CcDocumentChecksWorkspaceViewElement) =>
    panelsOf(view).reduce((sum, panel) => sum + panel.shadowRoot!.querySelectorAll("cc-checks-row").length, 0);
const cardAfterUpdate = async (view: CcDocumentChecksWorkspaceViewElement) => {
    await waitUntil(() => cardOf(view).progress !== undefined);
    await cardOf(view).updateComplete;
    return cardOf(view);
};
const ghostOf = (view: CcDocumentChecksWorkspaceViewElement) => view.shadowRoot!.querySelector("cc-checks-ghost");
const ghostGroups = (view: CcDocumentChecksWorkspaceViewElement) => [
    ...ghostOf(view)!.shadowRoot!.querySelectorAll("uui-box"),
];
const settle = async (view: CcDocumentChecksWorkspaceViewElement) => {
    await view.updateComplete;
    await cardOf(view)?.updateComplete;
};

describe("VIEW-3: every state looks like the same screen", () => {
    describe("AC1: never checked", () => {
        it("shows a card with Check now", async () => {
            const { view } = await open(summaryOf({ state: "NeverChecked" }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("Not checked yet");
            expect(buttonOf(view).getAttribute("label")).to.equal("Check now");
        });

        it("shows no panels", async () => {
            const { view } = await open(summaryOf({ state: "NeverChecked" }));
            expect(panelsOf(view).length).to.equal(0);
            expectNone(view.shadowRoot!.querySelector("cc-checks-foot"));
        });
    });

    describe("AC1a: never checked shows a ghost preview", () => {
        it("draws a faded Must fix (2 rows) and Suggestions (1 row) under the card", async () => {
            const { view } = await open(summaryOf({ state: "NeverChecked" }));
            const groups = ghostGroups(view);
            expect(groups.map((g) => g.querySelector("[slot='headline']")!.textContent!.trim())).to.deep.equal([
                "Must fix",
                "Suggestions",
            ]);
            expect(groups.map((g) => g.querySelectorAll(".row").length)).to.deep.equal([2, 1]);
        });

        it("hides the preview from assistive tech", async () => {
            const { view } = await open(summaryOf({ state: "NeverChecked" }));
            expect(ghostOf(view)!.getAttribute("aria-hidden")).to.equal("true");
        });

        it("has nothing in the preview to click", async () => {
            const { view } = await open(summaryOf({ state: "NeverChecked" }));
            expect(ghostOf(view)!.shadowRoot!.querySelectorAll("uui-button, a, button").length).to.equal(0);
        });

        it("draws no preview when the page has no checks", async () => {
            const { view } = await open(summaryOf({ state: "NoChecks" }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("No checks for this page");
            expectNone(ghostOf(view));
        });

        it("draws no preview when the checks couldn't be loaded", async () => {
            const { view } = await open(undefined, "failed");
            expectNone(ghostOf(view));
        });

        it("draws no preview for an all-passed page", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }));
            expectNone(ghostOf(view));
        });

        it("draws no preview for a checked page", async () => {
            const { view } = await open(withFailures());
            expectNone(ghostOf(view));
        });
    });

    describe("AC1b: a new, unsaved page", () => {
        it("says 'Save this page to check it' instead of 'We couldn't load the checks'", async () => {
            const { view, document } = await open(undefined, "failed");
            document.setIsNew(true);
            await waitUntil(() => text(cardOf(view), ".headline") === "Save this page to check it");
        });

        it("has no button on the card", async () => {
            const { view, document } = await open(undefined, "failed");
            document.setIsNew(true);
            await waitUntil(() => text(cardOf(view), ".headline") === "Save this page to check it");
            expectNone(cardOf(view).shadowRoot!.querySelector("uui-button"));
        });

        it("shows the same ghost preview as never checked", async () => {
            const { view, document } = await open(undefined, "failed");
            document.setIsNew(true);
            await waitUntil(() => ghostOf(view));
            expect(ghostGroups(view).map((g) => g.querySelectorAll(".row").length)).to.deep.equal([2, 1]);
        });

        it("shows the card for a saved page again once the page is saved", async () => {
            const { view, document } = await open(summaryOf({ state: "NeverChecked" }));
            document.setIsNew(true);
            await waitUntil(() => text(cardOf(view), ".headline") === "Save this page to check it");
            document.setIsNew(false);
            await waitUntil(() => text(cardOf(view), ".headline") === "Not checked yet");
        });
    });

    describe("AC2: all passed", () => {
        it("shows 'Ready to publish' with 'All 67 checks passed'", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("Ready to publish");
            expect(text(card, ".meta")).to.contain("All 67 checks passed.");
        });

        it("shows no rows", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }));
            expect(rowsShown(view)).to.equal(0);
        });

        it("is the card alone, with no passed line under it", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }));
            expectNone(view.shadowRoot!.querySelector("cc-checks-foot"));
        });
    });

    describe("AC3: no checks apply", () => {
        it("shows the plain 'No checks for this page' card", async () => {
            const { view } = await open(summaryOf({ state: "NoChecks" }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("No checks for this page");
        });

        it("has no button and no panels", async () => {
            const { view } = await open(summaryOf({ state: "NoChecks" }));
            await cardOf(view).updateComplete;
            expectNone(buttonOf(view));
            expect(panelsOf(view).length).to.equal(0);
        });
    });

    describe("even gaps: no empty section in the flex column", () => {
        // An empty panel draws nothing but is still a flex item, so the column's gap lands twice around it.
        it("renders only the Suggestions panel when nothing must be fixed", async () => {
            const { view } = await open(withFailures({ mustFix: [] }));
            expect(panelsOf(view).map((p) => p.heading)).to.deep.equal(["Suggestions"]);
        });

        it("renders only the Must fix panel when there are no suggestions", async () => {
            const { view } = await open(withFailures({ suggestions: [] }));
            expect(panelsOf(view).map((p) => p.heading)).to.deep.equal(["Must fix"]);
        });
    });

    describe("AC4: checking shows progress", () => {
        it("reads '38 of 67 done'", async () => {
            const { view, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("progress"));
            hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 38, targetsTotal: 67 } });
            await settle(view);
            expect(text(cardOf(view), ".meta")).to.contain("38 of 67 done");
        });

        it("shows the count when progress arrives before the card first paints", async () => {
            const { view, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("progress"));
            hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 1, targetsTotal: 2 } });
            expect(text(await cardAfterUpdate(view), ".meta")).to.contain("1 of 2 done");
        });

        it("disables Check again while it runs", async () => {
            const { view, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("progress"));
            await settle(view);
            expect(buttonOf(view).hasAttribute("disabled")).to.equal(true);
        });
    });

    describe("AC5: checking keeps the last results", () => {
        it("keeps the rows under the card", async () => {
            const { view, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("progress"));
            await settle(view);
            expect(rowsShown(view)).to.equal(2);
        });
    });

    describe("AC6: changed since asks to check again", () => {
        it("says the page changed and offers Check again", async () => {
            const { view } = await open(withFailures({ isStale: true }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("1 thing to fix last time");
            expect(text(card, ".meta")).to.contain("Check again to see what's left.");
            expect(buttonOf(view).getAttribute("look")).to.equal("primary");
        });

        it("says 'Passed last time' for a page that passed", async () => {
            const { view } = await open(summaryOf({ isStale: true, passedCount: 3, totalCount: 3 }));
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("Passed last time");
        });
    });

    describe("AC7: changed since keeps the last results", () => {
        it("shows the rows unchanged", async () => {
            const { view } = await open(withFailures({ isStale: true }));
            await settle(view);
            expect(rowsShown(view)).to.equal(2);
        });
    });

    describe("AC8: unsaved changes", () => {
        it("notes that checks run on the last saved version", async () => {
            const { view, document } = await open(withFailures());
            document.hasUnsavedChanges = true;
            document.touch();
            await waitUntil(() => view.shadowRoot!.querySelector("cc-checks-status-card")?.hasUnsavedChanges);
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".meta")).to.contain("Checks run on the last saved version.");
        });

        it("has no note when everything is saved", async () => {
            const { view } = await open(withFailures());
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".meta")).to.not.contain("last saved version");
        });

        it("drops the note again after a save", async () => {
            const { view, document } = await open(withFailures());
            document.hasUnsavedChanges = true;
            document.touch();
            await waitUntil(() => cardOf(view).hasUnsavedChanges);
            document.hasUnsavedChanges = false;
            document.touch();
            await waitUntil(() => !cardOf(view).hasUnsavedChanges);
        });
    });

    describe("AC9: run finishes", () => {
        it("reads the summary again when the run completes", async () => {
            const { view, reloads, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("complete"));
            expect(reloads()).to.equal(0);
            hub.emit("complete", { runId: "run-1", status: "Completed", items: [] });
            await waitUntil(() => reloads() === 1);
        });

        it("gives the button back", async () => {
            const { view, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("complete"));
            hub.emit("complete", { runId: "run-1", status: "Completed", items: [] });
            await waitUntil(() => !buttonOf(view).hasAttribute("disabled"));
        });
    });

    describe("AC10: couldn't load", () => {
        it("shows the card with Try again and no panels", async () => {
            const { view } = await open(undefined, "failed");
            const card = cardOf(view);
            await card.updateComplete;
            expect(text(card, ".headline")).to.equal("We couldn't load the checks");
            expect(buttonOf(view).getAttribute("label")).to.equal("Try again");
            expect(panelsOf(view).length).to.equal(0);
        });

        it("reads the summary again when Try again is clicked", async () => {
            const { view, reloads } = await open(undefined, "failed");
            await cardOf(view).updateComplete;
            buttonOf(view).click();
            await waitUntil(() => reloads() === 1);
        });
    });

    describe("AC11: run fails with a toast", () => {
        it("shows the error toast when the run can't start", async () => {
            const { view, notifications, failStart } = await open(withFailures());
            failStart();
            buttonOf(view).click();
            await waitUntil(() => notifications.toasts.length === 1);
            expect(notifications.toasts[0]).to.deep.equal({ color: "danger", message: "Could not start the run." });
        });

        it("shows the item's error when a run reports one", async () => {
            const { view, notifications, hub } = await open(withFailures());
            buttonOf(view).click();
            await waitUntil(() => hub.handlers.has("progress"));
            hub.emit("progress", { contentKey: "doc-1", error: "The AI service is down." });
            await waitUntil(() => notifications.toasts.length === 1);
            expect(notifications.toasts[0].message).to.equal("The AI service is down.");
        });
    });

    describe("AC12: run fails back to the last state", () => {
        it("puts the card back on its last state", async () => {
            const { view, notifications, failStart } = await open(withFailures());
            failStart();
            buttonOf(view).click();
            await waitUntil(() => notifications.toasts.length === 1);
            await waitUntil(() => cardOf(view).state === "checked");
            await settle(view);
            expect(text(cardOf(view), ".headline")).to.equal("Fix 1 thing before you publish");
            expect(buttonOf(view).hasAttribute("disabled")).to.equal(false);
        });

        it("does not read the summary again", async () => {
            const { view, reloads, notifications, failStart } = await open(withFailures());
            failStart();
            buttonOf(view).click();
            await waitUntil(() => notifications.toasts.length === 1);
            await settle(view);
            expect(reloads()).to.equal(0);
        });
    });
});

describe("VIEW-3: a run that can't be watched", () => {
    it("tells the card the run failed, with the toast message", async () => {
        const hub = new FakeHub();
        hub.start = async () => {
            throw new Error("blocked");
        };
        const events: string[] = [];
        const run = new CcCheckRun(
            { startRun: async () => "run-1", createHub: async () => hub },
            {
                onProgress: () => events.push("progress"),
                onError: (message) => events.push(`error:${message}`),
                onSettled: (outcome) => events.push(`settled:${outcome}`),
            },
        );
        await run.start("doc-1");
        expect(events).to.deep.equal(["error:Could not watch the run.", "settled:failed"]);
    });
});

describe("a run whose progress updates arrive replayed or out of order", () => {
    it("never moves the progress backwards on a replayed or out-of-order update", async () => {
        const hub = new FakeHub();
        const counts: number[] = [];
        const run = new CcCheckRun(
            { startRun: async () => "run-1", createHub: async () => hub },
            {
                onProgress: (progress) => counts.push(progress.done),
                onError: () => {},
                onSettled: () => {},
            },
        );
        await run.start("doc-1");
        await waitUntil(() => hub.handlers.has("progress"));
        const at = (done: number) => ({ contentKey: "doc-1", progress: { targetsCompleted: done, targetsTotal: 10 } });
        hub.emit("progress", at(2));
        hub.emit("progress", at(6));
        hub.emit("progress", at(1));
        hub.emit("progress", at(7));
        expect(counts).to.deep.equal([2, 6, 7]);
    });

    it("ignores an update with no targets, so it never shows 0 of 0", async () => {
        const hub = new FakeHub();
        const counts: string[] = [];
        const run = new CcCheckRun(
            { startRun: async () => "run-1", createHub: async () => hub },
            {
                onProgress: (progress) => counts.push(`${progress.done} of ${progress.total}`),
                onError: () => {},
                onSettled: () => {},
            },
        );
        await run.start("doc-1");
        await waitUntil(() => hub.handlers.has("progress"));
        hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 0, targetsTotal: 0 } });
        expect(counts).to.deep.equal([]);
    });

    it("shows the first update even when it is 0 of N", async () => {
        const hub = new FakeHub();
        const counts: string[] = [];
        const run = new CcCheckRun(
            { startRun: async () => "run-1", createHub: async () => hub },
            {
                onProgress: (progress) => counts.push(`${progress.done} of ${progress.total}`),
                onError: () => {},
                onSettled: () => {},
            },
        );
        await run.start("doc-1");
        await waitUntil(() => hub.handlers.has("progress"));
        hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 0, targetsTotal: 6 } });
        hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 0, targetsTotal: 6 } });
        hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 3, targetsTotal: 6 } });
        expect(counts).to.deep.equal(["0 of 6", "3 of 6"]);
    });
});

describe("VIEW-3: 'Checked ... ago' stays true", () => {
    it("moves the clock on when a new summary arrives, so a fresh check isn't dated in the future", async () => {
        const { view, badge, setSummary } = await open(withFailures());
        const realNow = Date.now;
        const later = realNow() + 10 * 60_000;
        Date.now = () => later;
        try {
            setSummary(withFailures({ checkedAtUtc: new Date(later).toISOString() }));
            await badge.refresh();
            await settle(view);
            expect(cardOf(view).now).to.be.at.least(later);
        } finally {
            Date.now = realNow;
        }
    });
});

describe("VIEW-3: a run over a flaky connection", () => {
    const startRun = async () => {
        const harness = await open(withFailures());
        buttonOf(harness.view).click();
        await waitUntil(() => harness.hub.invocations.length === 1);
        return harness;
    };

    it("joins the run's group by its id", async () => {
        const { hub } = await startRun();
        expect(hub.invocations[0]).to.deep.equal(["JoinRun", "run-1"]);
    });

    it("joins the group again after the connection comes back", async () => {
        const { hub } = await startRun();
        hub.reconnect();
        await waitUntil(() => hub.invocations.length === 2);
        expect(hub.invocations[1]).to.deep.equal(["JoinRun", "run-1"]);
    });

    it("stays on Checking after a reconnect", async () => {
        const { view, hub } = await startRun();
        hub.reconnect();
        await settle(view);
        expect(cardOf(view).state).to.equal("checking");
    });

    it("toasts when the connection is lost for good", async () => {
        const { hub, notifications } = await startRun();
        hub.drop();
        await waitUntil(() => notifications.toasts.length === 1);
        expect(notifications.toasts[0].message).to.equal("Lost the connection to the run.");
    });

    it("puts the card back on its last state when the connection is lost", async () => {
        const { view, hub } = await startRun();
        hub.drop();
        await waitUntil(() => cardOf(view).state === "checked");
        expect(buttonOf(view).hasAttribute("disabled")).to.equal(false);
    });

    it("closes the connection when the run settles", async () => {
        const { hub } = await startRun();
        hub.drop();
        await waitUntil(() => hub.stopCount === 1);
    });

    it("toasts an item's error once even when the run replays it on completion", async () => {
        const { hub, notifications } = await startRun();
        const failed = { contentKey: "doc-1", error: "The AI service is down." };
        hub.emit("progress", failed);
        hub.emit("complete", { runId: "run-1", status: "Completed", items: [failed] });
        await waitUntil(() => notifications.toasts.length === 1);
        expect(notifications.toasts.length).to.equal(1);
    });
});

describe("VIEW-3: a run outlives the tab", () => {
    it("shows Checking, with Check again disabled, when the tab is opened mid-run", async () => {
        const { host, view, hub, mountView } = await open(withFailures());
        buttonOf(view).click();
        await waitUntil(() => hub.invocations.length === 1);
        view.remove();

        const back = mountView();
        await waitUntil(() => back.shadowRoot!.querySelector("cc-checks-status-card"));
        await settle(back);
        expect(cardOf(back).state).to.equal("checking");
        expect(buttonOf(back).hasAttribute("disabled")).to.equal(true);
        expect(host.contains(back)).to.equal(true);
    });

    it("carries the progress over to the reopened tab", async () => {
        const { view, hub, mountView } = await open(withFailures());
        buttonOf(view).click();
        await waitUntil(() => hub.invocations.length === 1);
        hub.emit("progress", { contentKey: "doc-1", progress: { targetsCompleted: 38, targetsTotal: 67 } });
        view.remove();

        const back = mountView();
        await waitUntil(() => back.shadowRoot!.querySelector("cc-checks-status-card"));
        await settle(back);
        expect(text(cardOf(back), ".meta")).to.contain("38 of 67 done");
    });

    it("reads the summary again when the run ends with no tab open", async () => {
        const { view, hub, reloads } = await open(withFailures());
        buttonOf(view).click();
        await waitUntil(() => hub.invocations.length === 1);
        view.remove();
        hub.emit("complete", { runId: "run-1", status: "Completed", items: [] });
        await waitUntil(() => reloads() === 1);
    });

    it("stops watching the run when the workspace goes away", async () => {
        const { view, hub, badge } = await open(withFailures());
        buttonOf(view).click();
        await waitUntil(() => hub.invocations.length === 1);
        badge.destroy();
        expect(hub.stopCount).to.equal(1);
    });
});

describe("VIEW-3: a run stopped before its connection exists", () => {
    it("closes the connection that arrives late and never joins the run", async () => {
        const host = await fixture<TestHostElement>(html`<cc-test-states-host></cc-test-states-host>`);
        new FakeEntityContext(host);
        new FakeDocumentContext(host);
        const hub = new FakeHub();
        let opened = false;
        let building = false;
        let release!: () => void;
        const arrives = new Promise<void>((resolve) => (release = resolve));
        const badge = contextWith(
            host,
            {
                read: async () => {
                    opened = true;
                    return { data: summaryOf() };
                },
            },
            {
                startRun: async () => "run-1",
                createHub: async () => {
                    building = true;
                    await arrives;
                    return hub;
                },
            },
        );
        await waitUntil(() => opened);
        const started = badge.startRun();
        await waitUntil(() => building);
        badge.destroy();
        release();
        await started;

        expect(hub.stopCount).to.equal(1);
        expect(hub.invocations.length).to.equal(0);
    });
});

const footOf = (view: CcDocumentChecksWorkspaceViewElement) =>
    view.shadowRoot!.querySelector<CcChecksFootElement>("cc-checks-foot");
const footButtons = (view: CcDocumentChecksWorkspaceViewElement) =>
    [...(footOf(view)?.shadowRoot!.querySelectorAll("uui-button") ?? [])].map((b) => b.getAttribute("label"));

describe("VIEW-4: admins can see the technical detail", () => {
    describe("AC1: Show details is on the passed line", () => {
        it("sits on the 'other checks look good' line for a user with the Content Checks section", async () => {
            const { view } = await open(withFailures(), "loaded", ["content", "contentChecks"]);
            await settle(view);
            const line = footOf(view)!.shadowRoot!.querySelector(".line")!;
            expect(line.querySelector("uui-button")!.getAttribute("label")).to.equal("Show details");
            expect(line.textContent).to.contain("5 other checks look good");
        });

        it("also sits on the passed line when everything passed", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }), "loaded", ["contentChecks"]);
            await settle(view);
            expect(text(footOf(view)!, ".text")).to.equal("67 checks passed");
            expect(footButtons(view)).to.deep.equal(["Show details"]);
        });
    });

    describe("AC2: Show details opens the table", () => {
        it("draws the details under the foot when clicked, and hides them again", async () => {
            const { view } = await open(withFailures(), "loaded", ["contentChecks"]);
            await settle(view);
            expectNone(view.shadowRoot!.querySelector("cc-checks-details"));
            footOf(view)!.shadowRoot!.querySelector<HTMLElement>("uui-button")!.click();
            await waitUntil(() => view.shadowRoot!.querySelector("cc-checks-details"));
            await footOf(view)!.updateComplete;
            expect(footButtons(view)).to.deep.equal(["Hide details"]);
            footOf(view)!.shadowRoot!.querySelector<HTMLElement>("uui-button")!.click();
            await waitUntil(() => !view.shadowRoot!.querySelector("cc-checks-details"));
        });

        it("hands the active variant's culture to the details, so they read that culture's results", async () => {
            const { view, document } = await open(withFailures(), "loaded", ["contentChecks"]);
            await settle(view);
            document.setCulture("da-DK");
            footOf(view)!.shadowRoot!.querySelector<HTMLElement>("uui-button")!.click();
            await waitUntil(() => view.shadowRoot!.querySelector("cc-checks-details"));
            const details = view.shadowRoot!.querySelector("cc-checks-details") as HTMLElement & { culture?: string };
            await waitUntil(() => details.culture === "da-DK");
            expect(details.culture).to.equal("da-DK");
        });
    });

    describe("AC1: any checked page", () => {
        it("gives an admin Show details even when every check failed", async () => {
            const { view } = await open(withFailures({ passedCount: 0, totalCount: 2 }), "loaded", ["contentChecks"]);
            await settle(view);
            expect(footButtons(view)).to.deep.equal(["Show details"]);
            expectNone(footOf(view)!.shadowRoot!.querySelector(".text"));
        });

        it("gives an editor no foot on a page where every check failed", async () => {
            const { view } = await open(withFailures({ passedCount: 0, totalCount: 2 }), "loaded", ["content"]);
            await settle(view);
            await footOf(view)!.updateComplete;
            expect(footOf(view)!.shadowRoot!.querySelector("uui-box") === null).to.equal(true);
        });
    });

    describe("AC4: editors don't see it", () => {
        it("has no Show details button for a user without the Content Checks section", async () => {
            const { view } = await open(withFailures(), "loaded", ["content", "media"]);
            await settle(view);
            expect(footButtons(view)).to.not.include("Show details");
        });

        it("has no Show details button when the current user isn't known", async () => {
            const { view } = await open(withFailures());
            await settle(view);
            expect(footButtons(view)).to.not.include("Show details");
        });

        it("draws no passed line at all on an all-passed page", async () => {
            const { view } = await open(summaryOf({ passedCount: 67, totalCount: 67 }), "loaded", ["content"]);
            await settle(view);
            expectNone(footOf(view));
        });
    });
});

describe("VIEW-4: checks skipped because a blocking check failed", () => {
    const footText = (view: CcDocumentChecksWorkspaceViewElement) =>
        [...footOf(view)!.shadowRoot!.querySelectorAll(".line .text")].map((l) =>
            l.textContent!.replace(/\s+/g, " ").trim(),
        );

    it("shows them as 'will run once the must-fix items are fixed', not as couldn't be checked", async () => {
        const { view } = await open(withFailures({ skippedCount: 3 }));
        await settle(view);
        expect(footText(view)).to.deep.equal([
            "5 other checks look good",
            "3 more checks will run once the must-fix items are fixed.",
        ]);
    });

    it("names the must-fix ones and says publishing is blocked when the summary says skipped checks are the cause", async () => {
        const { view } = await open(
            withFailures({
                skippedCount: 2,
                skippedMandatoryCount: 1,
                blocksPublish: true,
                blocksPublishFromSkipped: true,
            }),
        );
        await settle(view);
        expect(footText(view)).to.include(
            "2 more checks, 1 of them must-fix, will run once the must-fix items are fixed. Publishing is blocked until these can be checked.",
        );
    });

    it("has no Try again button for them", async () => {
        const { view } = await open(withFailures({ skippedCount: 3 }));
        await settle(view);
        expectNone(footOf(view)!.shadowRoot!.querySelector("uui-button[label='Try again']"));
    });

    it("keeps the couldn't-be-checked line and Try again for checks that couldn't be evaluated", async () => {
        const { view } = await open(withFailures({ skippedCount: 2, notEvaluatedCount: 1 }));
        await settle(view);
        expect(footText(view)).to.include("1 couldn't be checked right now.");
        expect(footOf(view)!.shadowRoot!.querySelector("uui-button[label='Try again']")).to.not.equal(null);
    });
});

describe("VIEW-1: Try again on the couldn't-be-checked line", () => {
    it("waits while a run is in progress", async () => {
        const { view } = await open(withFailures({ notEvaluatedCount: 1 }));
        await settle(view);
        footOf(view)!.shadowRoot!.querySelector<HTMLElement>("uui-button[label='Try again']")!.click();
        await waitUntil(() =>
            footOf(view)!.shadowRoot!.querySelector("uui-button[label='Try again']")!.hasAttribute("disabled"),
        );
    });

    it("starts a run when clicked", async () => {
        const { view, hub } = await open(withFailures({ notEvaluatedCount: 1 }));
        await settle(view);
        footOf(view)!.shadowRoot!.querySelector<HTMLElement>("uui-button[label='Try again']")!.click();
        await waitUntil(() => hub.handlers.has("complete"));
    });
});

describe("VIEW-3: results still arrive when the live connection is off", () => {
    const running = { runId: "run-1", status: "Running", items: [] } as const;
    const completed = { runId: "run-1", status: "Completed", items: [] } as const;

    function watch(hub: FakeHub, polls: Array<typeof running | typeof completed | undefined>) {
        const events: string[] = [];
        let polled = 0;
        const run = new CcCheckRun(
            {
                startRun: async () => "run-1",
                createHub: async () => hub,
                getRun: async () => polls[Math.min(polled++, polls.length - 1)],
                pollIntervalMs: 5,
            },
            {
                onProgress: () => events.push("progress"),
                onError: (message) => events.push(`error:${message}`),
                onSettled: (outcome) => events.push(`settled:${outcome}`),
            },
        );
        return { run, events, polled: () => polled };
    }

    it("polls the run and finishes it when the hub refuses to connect", async () => {
        const hub = new FakeHub();
        hub.start = async () => {
            throw new Error("blocked");
        };
        const { run, events } = watch(hub, [running, completed]);
        await run.start("doc-1");
        await waitUntil(() => events.includes("settled:finished"));
        expect(events).to.deep.equal(["settled:finished"]);
    });

    it("polls the run when the hub drops for good", async () => {
        const hub = new FakeHub();
        const { run, events } = watch(hub, [completed]);
        await run.start("doc-1");
        hub.drop();
        await waitUntil(() => events.includes("settled:finished"));
        expect(hub.stopCount).to.equal(1);
    });

    it("gives up after repeated failed polls", async () => {
        const hub = new FakeHub();
        hub.start = async () => {
            throw new Error("blocked");
        };
        const { run, events } = watch(hub, [undefined]);
        await run.start("doc-1");
        await waitUntil(() => events.includes("settled:failed"));
        expect(events).to.deep.equal(["error:Lost the connection to the run.", "settled:failed"]);
    });

    it("stops polling when stopped", async () => {
        const hub = new FakeHub();
        hub.start = async () => {
            throw new Error("blocked");
        };
        const { run, polled } = watch(hub, [running]);
        await run.start("doc-1");
        await waitUntil(() => polled() >= 1);
        run.stop();
        const at = polled();
        // Longer than the 5ms interval, so a leftover timer would have polled again.
        await aTimeout(30);
        expect(polled()).to.equal(at);
    });

    it("does not poll while the hub is connected", async () => {
        const { run, polled } = watch(new FakeHub(), [running]);
        await run.start("doc-1");
        await aTimeout(30);
        run.stop();
        expect(polled()).to.equal(0);
    });
});

describe("VIEW-3: a user who can't update the page can't start a run", () => {
    it("shows Check again when the user may run checks", async () => {
        const { view } = await open(withFailures());
        expect(buttonOf(view)).to.not.equal(null);
    });

    it("hides Check again on a checked page", async () => {
        const { view } = await open(withFailures({ canRun: false }));
        await settle(view);
        expectNone(buttonOf(view));
    });

    it("hides Check now on a page that was never checked", async () => {
        const { view } = await open(summaryOf({ state: "NeverChecked", canRun: false, totalCount: 3 }));
        await settle(view);
        expect(cardOf(view).state).to.equal("never");
        expectNone(buttonOf(view));
    });

    it("still lists the saved results", async () => {
        const { view } = await open(withFailures({ canRun: false }));
        await settle(view);
        expect(rowsShown(view)).to.equal(2);
    });

    it("hides the foot's Try again for checks that couldn't be evaluated", async () => {
        const { view } = await open(withFailures({ canRun: false, notEvaluatedCount: 2 }));
        await settle(view);
        const foot = view.shadowRoot!.querySelector("cc-checks-foot")!;
        expectNone(foot.shadowRoot!.querySelector("uui-button[label='Try again']"));
    });
});

describe("VIEW-5: Suggest a fix and Undo on the Checks tab", () => {
    before(loadTranslations);

    const suggestablePlace: CheckSummaryPlace = { propertyAlias: "metaDescription", path: [], canSuggest: true };
    const suggestableItem = (key: string): CheckSummaryItem => ({ ...item(key), places: [suggestablePlace] });
    const rowOf = (view: CcDocumentChecksWorkspaceViewElement, key: string) =>
        panelsOf(view)
            .flatMap((panel) => [...panel.shadowRoot!.querySelectorAll("cc-checks-row")])
            .find((row) => row.item?.key === key)!;
    const clickIn = (row: Element, name: string) => (findButton(row.shadowRoot!, name) as HTMLElement).click();

    /** The open Checks tab with a modal manager, and Umbraco.AI's tools replaced by ones the spec holds. */
    async function openSuggestable() {
        const opened = await open(
            withFailures({ mustFix: [suggestableItem("must")], suggestions: [suggestableItem("nice")] }),
        );
        await settle(opened.view);
        const modals = new UmbModalManagerContext(opened.host);
        umbExtensionsRegistry.registerMany(
            documentChecksManifests.filter((m) => m.type === "modal" && !umbExtensionsRegistry.isRegistered(m.alias)),
        );
        let release!: () => void;
        const hold = new Promise<void>((resolve) => (release = resolve));
        const calls = { placed: 0 };
        let refuseWith: string | undefined;
        const tools: SuggestionApplyTools = {
            placeValue: async () => {
                calls.placed++;
                await hold;
                return "old";
            },
            applyValueChange: async () => (refuseWith ? { success: false, error: refuseWith } : { success: true }),
        };
        opened.view.applyTools = tools;
        return {
            ...opened,
            modals,
            calls,
            release,
            refuse: (message: string) => (refuseWith = message),
        };
    }

    describe("Scenario: the Suggest a fix button on a Must fix row", () => {
        it("opens the modal for the row's place, with the danger level", async () => {
            const { view, modals } = await openSuggestable();
            clickIn(rowOf(view, "must"), "Suggest a fix");
            await waitUntil(() => openModals(modals).length > 0);
            const data = openModals(modals)[0]?.data as { place?: unknown; level?: string } | undefined;
            expect([data?.place, data?.level]).to.deep.equal([suggestablePlace, "danger"]);
        });
    });

    describe("Scenario: the Suggest a fix button on a Suggestions row", () => {
        it("opens the modal with the warning level", async () => {
            const { view, modals } = await openSuggestable();
            clickIn(rowOf(view, "nice"), "Suggest a fix");
            await waitUntil(() => openModals(modals).length > 0);
            expect((openModals(modals)[0]?.data as { level?: string } | undefined)?.level).to.equal("warning");
        });
    });

    describe("Scenario: the pending note beside the failure count", () => {
        const otherPlace: CheckSummaryPlace = { propertyAlias: "title", path: [], canSuggest: true };
        const pendingOf = (view: CcDocumentChecksWorkspaceViewElement) =>
            cardOf(view).shadowRoot!.querySelector("[data-mark='applied-pending']");
        const pendingText = (view: CcDocumentChecksWorkspaceViewElement) => pendingOf(view)?.textContent?.trim();

        it("shows no note before anything is applied", async () => {
            const { view } = await openSuggestable();
            expectNone(pendingOf(view));
        });

        it("says '1 applied, save to keep' after one Apply", async () => {
            const { view, badge } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            await waitUntil(() => pendingOf(view));
            expect(pendingText(view)).to.equal("1 applied, save to keep");
        });

        it("counts places, not rows", async () => {
            const { view, badge } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            badge.markApplied(otherPlace, "old", "new");
            await waitUntil(() => pendingText(view) === "2 applied, save to keep");
        });

        it("leaves the failure count as it was", async () => {
            const { view, badge } = await openSuggestable();
            const before = text(cardOf(view), ".headline");
            badge.markApplied(suggestablePlace, "old", "new");
            await waitUntil(() => pendingOf(view));
            const headline = cardOf(view).shadowRoot!.querySelector(".headline")!.cloneNode(true) as Element;
            headline.querySelector(".pending")!.remove();
            expect(headline.textContent!.replace(/\s+/g, " ").trim()).to.equal(before);
        });

        it("goes down to 1 when one place is undone", async () => {
            const { view, badge } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            badge.markApplied(otherPlace, "old", "new");
            await waitUntil(() => pendingText(view) === "2 applied, save to keep");
            badge.clearApplied(otherPlace);
            await waitUntil(() => pendingText(view) === "1 applied, save to keep");
        });

        it("goes away when the last place is undone", async () => {
            const { view, badge } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            await waitUntil(() => pendingOf(view));
            badge.clearApplied(suggestablePlace);
            await waitUntil(() => !pendingOf(view));
        });

        it("goes away when the page is saved", async () => {
            const { view, badge, document } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            await waitUntil(() => pendingOf(view));
            document.touch();
            await waitUntil(() => !pendingOf(view));
        });

        it("goes away when the checks run again", async () => {
            const { view, badge } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", "new");
            await waitUntil(() => pendingOf(view));
            void badge.startRun();
            await waitUntil(() => !pendingOf(view));
        });
    });

    describe("Scenario: Undo is clicked twice while the first is still putting the value back", () => {
        it("puts the value back once", async () => {
            const { view, badge, calls, release } = await openSuggestable();
            badge.markApplied(suggestablePlace, "old", undefined);
            await settle(view);
            const row = rowOf(view, "must");
            await waitUntil(() => findButton(row.shadowRoot!, "Undo"));
            clickIn(row, "Undo");
            clickIn(row, "Undo");
            release();
            await waitUntil(() => badge.getApplied(suggestablePlace) === undefined);
            expect(calls.placed).to.equal(1);
        });
    });

    describe("Scenario: Undo can't put the value back", () => {
        it("shows the reason and keeps the Undo button", async () => {
            const { view, badge, notifications, release, refuse } = await openSuggestable();
            refuse("You can't edit this field in English.");
            release();
            badge.markApplied(suggestablePlace, "old", undefined);
            await settle(view);
            const row = rowOf(view, "must");
            await waitUntil(() => findButton(row.shadowRoot!, "Undo"));
            clickIn(row, "Undo");
            await waitUntil(() => notifications.toasts.length === 1);
            expect([notifications.toasts[0].message, badge.getApplied(suggestablePlace) !== undefined]).to.deep.equal([
                "You can't edit this field in English.",
                true,
            ]);
        });
    });

    describe("Scenario: the editor cancels the Replace your changes? question on Undo", () => {
        it("keeps the Undo button and shows no error", async () => {
            const { view, badge, notifications, modals, release } = await openSuggestable();
            release();
            // The page holds nothing, so a different applied value reads as the editor's later edit.
            badge.markApplied(suggestablePlace, "old", "What Apply left");
            await settle(view);
            const row = rowOf(view, "must");
            await waitUntil(() => findButton(row.shadowRoot!, "Undo"));
            clickIn(row, "Undo");
            await waitUntil(() => openModals(modals).length > 0);
            openModals(modals)[0].reject();
            const asked = openModals(modals).length;
            // A click is ignored until the cancelled Undo has finished, so a new question means nothing is still to come.
            await waitUntil(() => {
                clickIn(row, "Undo");
                return openModals(modals).length > asked;
            });
            expect([notifications.toasts.length, badge.getApplied(suggestablePlace) !== undefined]).to.deep.equal([
                0,
                true,
            ]);
        });
    });
});
