// SF9: Apply and undo a suggestion
import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { UmbModalManagerContext } from "@umbraco-cms/backoffice/modal";
import "../components/checks-row.element.js";
import type { CcChecksRowElement } from "../components/checks-row.element.js";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
// Type-only: erased at build, so this file loads before these modules exist. The modules
// themselves are imported in each scenario's beforeEach.
import type * as ApplySuggestionModule from "./apply-suggestion.js";
import type { CcSuggestFixModalElement } from "./suggest-fix-modal.element.js";
import { expectNone } from "../../test-utils/expect-none.js";
import { findButton } from "../../test-utils/find-button.js";
import { loadTranslations } from "../../test-utils/load-translations.js";
import {
    blockList,
    FakeDocumentWorkspace,
    FakeModalContext,
    FakeSuggestionApplyTools,
    FakeSuggestionRepository,
    openModals,
    suggested,
    valueAt,
    type SuggestTestHostElement,
} from "../../test-utils/suggest-fix-fakes.js";

type SuggestablePlace = CheckSummaryPlace;

const searchDescription: SuggestablePlace = {
    propertyAlias: "metaDescription",
    path: [],
    canSuggest: true,
};

// An FAQ answer two blocks deep: Content Rows > FAQ block > FAQ item > Answer.
const faqAnswer: SuggestablePlace = {
    propertyAlias: "answer",
    path: [
        { propertyAlias: "contentRows", elementKey: "faq-block", fallbackLabel: "FAQ: Pricing questions" },
        { propertyAlias: "items", elementKey: "faq-cancel", fallbackLabel: "Can I cancel any time?" },
    ],
    canSuggest: true,
};

const otherFaqAnswer = [faqAnswer.path[0], { propertyAlias: "items", elementKey: "faq-refund" }];

const contentRows = (cancelAnswer: string, refundAnswer = "Within 30 days.") =>
    blockList({
        key: "faq-block",
        values: [
            {
                alias: "items",
                value: blockList(
                    { key: "faq-cancel", values: [{ alias: "answer", value: cancelAnswer }] },
                    { key: "faq-refund", values: [{ alias: "answer", value: refundAnswer }] },
                ),
            },
        ],
    });

/** A host with the open page and a modal manager (for the "Replace your changes?" confirm). */
async function openPage(values: Array<[alias: string, open: unknown, saved?: unknown]>) {
    const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
    const page = new FakeDocumentWorkspace(host);
    const modals = new UmbModalManagerContext(host);
    for (const [alias, open, saved] of values) page.setValues(alias, open, saved ?? open);
    return { host, page, modals, tools: new FakeSuggestionApplyTools() };
}

let modalsUnnamed: ReturnType<typeof openModals>[number];

const loadApply = (): Promise<typeof ApplySuggestionModule> => import("./apply-suggestion.js");

const appliedRow = (): CheckSummaryItem => ({
    key: "row",
    instruction: "Shorten the search description to 160 characters",
    where: ["SEO", "Search description"],
    places: [searchDescription],
    isWholePage: false,
    namesBlock: false,
});

async function renderRow(isApplied: boolean) {
    // The view tells the row which places were applied, from the Checks workspace context.
    const element = await fixture<CcChecksRowElement>(
        html`<cc-checks-row .item=${appliedRow()} .isApplied=${() => isApplied}></cc-checks-row>`,
    );
    await element.updateComplete;
    return element;
}

describe("Feature: apply and undo a suggestion", () => {
    before(loadTranslations);

    describe("Scenario: apply a top-level value", () => {
        let page: FakeDocumentWorkspace;

        beforeEach(async () => {
            const opened = await openPage([["metaDescription", "An old description"]]);
            page = opened.page;
            const { applySuggestion } = await loadApply();
            await applySuggestion(
                opened.host,
                { place: searchDescription, value: "A new description", basedOn: "An old description" },
                opened.tools,
            );
        });

        it("the open page's Search description holds the suggested value", () => {
            expect(page.getPropertyValue("metaDescription")).to.equal("A new description");
        });
    });

    describe("Scenario: apply a nested value", () => {
        let page: FakeDocumentWorkspace;

        beforeEach(async () => {
            const opened = await openPage([["contentRows", contentRows("Yes.")]]);
            page = opened.page;
            const { applySuggestion } = await loadApply();
            await applySuggestion(
                opened.host,
                { place: faqAnswer, value: "Yes, any time, from your account page.", basedOn: "Yes." },
                opened.tools,
            );
        });

        it("that FAQ item's answer in the open page holds the suggested value", () => {
            expect(valueAt(page.getPropertyValue("contentRows"), faqAnswer.path, "answer")).to.equal(
                "Yes, any time, from your account page.",
            );
        });
    });

    describe("Scenario: other unsaved edits in the same Content Rows survive", () => {
        let page: FakeDocumentWorkspace;

        beforeEach(async () => {
            const opened = await openPage([
                ["contentRows", contentRows("Yes.", "Within 14 days, unsaved."), contentRows("Yes.")],
            ]);
            page = opened.page;
            const { applySuggestion } = await loadApply();
            await applySuggestion(
                opened.host,
                { place: faqAnswer, value: "Yes, any time, from your account page.", basedOn: "Yes." },
                opened.tools,
            );
        });

        it("the other FAQ item keeps its unsaved edit", () => {
            expect(valueAt(page.getPropertyValue("contentRows"), otherFaqAnswer, "answer")).to.equal(
                "Within 14 days, unsaved.",
            );
        });
    });

    describe("Scenario: Apply saves nothing", () => {
        let page: FakeDocumentWorkspace;
        let savedBefore: unknown;

        beforeEach(async () => {
            const opened = await openPage([["metaDescription", "An old description"]]);
            page = opened.page;
            savedBefore = structuredClone(page.getPersistedData());
            const { applySuggestion } = await loadApply();
            await applySuggestion(
                opened.host,
                { place: searchDescription, value: "A new description", basedOn: "An old description" },
                opened.tools,
            );
        });

        it("the saved page is unchanged", () => {
            expect(page.getPersistedData()).to.deep.equal(savedBefore);
        });
    });

    describe("Scenario: the row shows Applied once the modal closes", () => {
        let element: CcChecksRowElement;

        beforeEach(async () => {
            element = await renderRow(true);
        });

        it('the place\'s second line reads "Applied. Save the page to keep it."', () => {
            expect(element.shadowRoot!.textContent).to.contain("Applied. Save the page to keep it.");
        });
    });

    describe("Scenario: Undo takes the Suggest button's place", () => {
        let element: CcChecksRowElement;

        beforeEach(async () => {
            element = await renderRow(true);
        });

        it("an Undo button shows", () => {
            expect(findButton(element.shadowRoot!, "Undo")).to.not.equal(null);
        });

        it("the Suggest a fix button is gone", () => {
            expectNone(findButton(element.shadowRoot!, "Suggest a fix"));
        });
    });

    describe("Scenario: Undo", () => {
        let page: FakeDocumentWorkspace;
        let modals: UmbModalManagerContext;
        let undone: Awaited<ReturnType<typeof ApplySuggestionModule.undoSuggestion>>;

        beforeEach(async () => {
            const opened = await openPage([["metaDescription", "An old description"]]);
            page = opened.page;
            const { applySuggestion, undoSuggestion } = await loadApply();
            const result = await applySuggestion(
                opened.host,
                { place: searchDescription, value: "A new description", basedOn: "An old description" },
                opened.tools,
            );
            if (!result.applied) throw new Error("Apply didn't apply");
            undone = await undoSuggestion(
                opened.host,
                { place: searchDescription, previousValue: result.previousValue, appliedValue: result.appliedValue },
                opened.tools,
            );
            modals = opened.modals;
        });

        it("the field holds its value from before Apply", () => {
            expect(page.getPropertyValue("metaDescription")).to.equal("An old description");
        });

        it("the field is back without asking, as nothing changed it since Apply", () => {
            expect(undone).to.deep.equal({ undone: true });
            expect(openModals(modals)).to.have.length(0);
        });
    });

    describe("Scenario: Undo after the editor changed the field", () => {
        let page: FakeDocumentWorkspace;
        let modals: UmbModalManagerContext;
        let undoing: Promise<Awaited<ReturnType<typeof ApplySuggestionModule.undoSuggestion>>>;

        beforeEach(async () => {
            const opened = await openPage([["metaDescription", "An old description"]]);
            page = opened.page;
            modals = opened.modals;
            const { applySuggestion, undoSuggestion } = await loadApply();
            const result = await applySuggestion(
                opened.host,
                { place: searchDescription, value: "A new description", basedOn: "An old description" },
                opened.tools,
            );
            if (!result.applied) throw new Error("Apply didn't apply");
            await page.setPropertyValue("metaDescription", "The editor's own text");
            // Not awaited: Undo waits for the confirm's answer.
            undoing = undoSuggestion(
                opened.host,
                {
                    place: searchDescription,
                    previousValue: result.previousValue,
                    appliedValue: result.appliedValue,
                    fieldName: "Search description",
                },
                opened.tools,
            );
            await waitUntil(() => openModals(modals).length > 0);
        });

        it('the "Replace your changes?" confirm opens', () => {
            expect((openModals(modals)[0]?.data as { headline?: string } | undefined)?.headline).to.equal(
                "Replace your changes?",
            );
        });

        it("the confirm names the field in bold", () => {
            expect(String((openModals(modals)[0]?.data as { content?: string }).content)).to.contain(
                "<strong>Search description</strong>",
            );
        });

        it("the field keeps the editor's text until they answer", () => {
            expect(page.getPropertyValue("metaDescription")).to.equal("The editor's own text");
        });

        it("Cancel keeps the editor's text and reports Undo as cancelled", async () => {
            openModals(modals)[0].reject();
            expect(await undoing).to.deep.equal({ undone: false, reason: "cancelled" });
            expect(page.getPropertyValue("metaDescription")).to.equal("The editor's own text");
        });

        it("Replace puts the old value back", async () => {
            openModals(modals)[0].submit();
            expect(await undoing).to.deep.equal({ undone: true });
            expect(page.getPropertyValue("metaDescription")).to.equal("An old description");
        });
    });

    describe("sad path", () => {
        describe("Scenario: the field changed after the suggestion was written", () => {
            let modals: UmbModalManagerContext;

            beforeEach(async () => {
                const opened = await openPage([["metaDescription", "The editor's own text", "An old description"]]);
                modals = opened.modals;
                const { applySuggestion } = await loadApply();
                // Not awaited: Apply waits for the confirm's answer.
                void applySuggestion(
                    opened.host,
                    { place: searchDescription, value: "A new description", basedOn: "An old description" },
                    opened.tools,
                );
                await waitUntil(() => openModals(modals).length > 0);
            });

            it('the "Replace your changes?" confirm opens', () => {
                expect((openModals(modals)[0]?.data as { headline?: string } | undefined)?.headline).to.equal(
                    "Replace your changes?",
                );
            });
        });

        describe("Scenario: the confirm names the field in bold", () => {
            let content: string;

            beforeEach(async () => {
                const opened = await openPage([["metaDescription", "The editor's own text", "An old description"]]);
                const { applySuggestion } = await loadApply();
                void applySuggestion(
                    opened.host,
                    {
                        place: searchDescription,
                        value: "A new description",
                        basedOn: "An old description",
                        fieldName: "Search <b>description</b>",
                    },
                    opened.tools,
                );
                await waitUntil(() => openModals(opened.modals).length > 0);
                content = String((openModals(opened.modals)[0].data as { content?: string }).content);
            });

            it("the name sits in a strong tag", () => {
                expect(content).to.contain("<strong>");
            });

            it("the name's own markup is escaped", () => {
                expect(content).to.not.contain("<b>description</b>");
            });
        });

        describe("Scenario: basedOn arrives as JSON text of the field's value", () => {
            let modals: UmbModalManagerContext;
            let result: Awaited<ReturnType<typeof ApplySuggestionModule.applySuggestion>>;

            beforeEach(async () => {
                const richText = { markup: "<p>Old</p>", blocks: null };
                const opened = await openPage([["metaDescription", richText]]);
                modals = opened.modals;
                const { applySuggestion } = await loadApply();
                result = await applySuggestion(
                    opened.host,
                    {
                        place: searchDescription,
                        value: { markup: "<p>New</p>", blocks: null },
                        basedOn: JSON.stringify(richText),
                    },
                    opened.tools,
                );
            });

            it("applies without asking", () => {
                expect(result.applied).to.equal(true);
            });

            it("opens no confirm", () => {
                expect(openModals(modals)).to.have.length(0);
            });
        });

        describe("Scenario: the confirm names no field", () => {
            beforeEach(async () => {
                const opened = await openPage([["metaDescription", "The editor's own text", "An old description"]]);
                const { applySuggestion } = await loadApply();
                void applySuggestion(
                    opened.host,
                    { place: searchDescription, value: "A new description", basedOn: "An old description" },
                    opened.tools,
                );
                await waitUntil(() => openModals(opened.modals).length > 0);
                modalsUnnamed = openModals(opened.modals)[0];
            });

            it("reads without a gap where the name would be", () => {
                expect(String((modalsUnnamed.data as { content?: string }).content)).to.not.contain("changed  after");
            });
        });

        describe("Scenario: Cancel on the confirm keeps the editor's value", () => {
            let page: FakeDocumentWorkspace;

            beforeEach(async () => {
                const opened = await openPage([["metaDescription", "The editor's own text", "An old description"]]);
                page = opened.page;
                const { applySuggestion } = await loadApply();
                const applying = applySuggestion(
                    opened.host,
                    { place: searchDescription, value: "A new description", basedOn: "An old description" },
                    opened.tools,
                );
                await waitUntil(() => openModals(opened.modals).length > 0);
                openModals(opened.modals)[0].reject();
                await applying;
            });

            it("the field keeps the editor's value", () => {
                expect(page.getPropertyValue("metaDescription")).to.equal("The editor's own text");
            });
        });

        describe("Scenario: the adapter refuses a field the editor can't edit in this language", () => {
            let modal: CcSuggestFixModalElement;
            let modalContext: FakeModalContext;

            beforeEach(async () => {
                await import("./suggest-fix-modal.element.js");
                const opened = await openPage([["metaDescription", "An old description"]]);
                opened.tools.refuseWith = "You can't edit this field in English.";
                const repository = new FakeSuggestionRepository();
                modalContext = new FakeModalContext();
                modal = document.createElement("cc-suggest-fix-modal") as CcSuggestFixModalElement;
                Object.assign(modal, {
                    repository,
                    applyTools: opened.tools,
                    modalContext,
                    data: { place: searchDescription, where: ["SEO"], fieldName: "Search description" },
                });
                opened.host.appendChild(modal);
                await modal.updateComplete;
                repository.respond({ data: suggested() });
                await new Promise((resolve) => setTimeout(resolve));
                await modal.updateComplete;
                (findButton(modal.shadowRoot!, "Apply") as HTMLElement).click();
                await new Promise((resolve) => setTimeout(resolve));
                await modal.updateComplete;
            });

            it("the modal stays open", () => {
                expect(modalContext.submitted).to.equal(0);
            });

            it("the adapter's message shows under Suggested", () => {
                expect(modal.shadowRoot!.textContent).to.contain("You can't edit this field in English.");
            });
        });
    });

    describe("Scenario: Apply is in flight in the modal", () => {
        let modal: CcSuggestFixModalElement;
        let modalContext: FakeModalContext;
        let tools: FakeSuggestionApplyTools;
        let release: () => void;

        const applyButton = () => findButton(modal.shadowRoot!, "Apply") as HTMLElement;
        beforeEach(async () => {
            await import("./suggest-fix-modal.element.js");
            const opened = await openPage([["metaDescription", "An old description"]]);
            tools = opened.tools;
            tools.hold = new Promise<void>((resolve) => (release = resolve));
            const repository = new FakeSuggestionRepository();
            modalContext = new FakeModalContext();
            modal = document.createElement("cc-suggest-fix-modal") as CcSuggestFixModalElement;
            Object.assign(modal, {
                repository,
                applyTools: tools,
                modalContext,
                data: { place: searchDescription, where: ["SEO"], fieldName: "Search description" },
            });
            opened.host.appendChild(modal);
            await modal.updateComplete;
            repository.respond({ data: suggested() });
            await waitUntil(() => applyButton() && !applyButton().hasAttribute("disabled"));
            applyButton().click();
            await waitUntil(() => applyButton().getAttribute("state") === "waiting");
            // A second click while the first is still placing.
            applyButton().click();
            await modal.updateComplete;
        });

        afterEach(() => release());

        it("the Apply button shows it is waiting", () => {
            expect(applyButton().getAttribute("state")).to.equal("waiting");
        });

        it("the value is placed once, however often Apply is clicked", () => {
            expect(tools.placeCalls).to.equal(1);
        });

        it("the modal stays open until placing is done", () => {
            expect(modalContext.submitted).to.equal(0);
        });

        it("the modal closes with the applied value when placing is done", async () => {
            release();
            await waitUntil(() => modalContext.submitted === 1);
            expect(modalContext.submitted).to.equal(1);
        });
    });
});

describe("Feature: apply to a language's field inside a shared block list", () => {
    before(loadTranslations);

    // The Content Rows property doesn't vary by language, so the page holds it on the invariant variant;
    // the answer inside the block is a Danish one.
    const danishAnswer: SuggestablePlace = { ...faqAnswer, culture: "da" };

    describe("Scenario: the Danish answer is applied", () => {
        let page: FakeDocumentWorkspace;
        let tools: FakeSuggestionApplyTools;
        let result: ApplySuggestionModule.ApplyResult;

        beforeEach(async () => {
            const opened = await openPage([["contentRows", contentRows("Nej.")]]);
            opened.page.storeOn("contentRows", null);
            page = opened.page;
            tools = opened.tools;
            const { applySuggestion } = await loadApply();
            result = await applySuggestion(
                opened.host,
                { place: danishAnswer, value: "Ja, det er open source.", basedOn: "Nej." },
                tools,
            );
        });

        it("the shared block list is sent as the top-level value", () => {
            expect(tools.rootValues[0]).to.deep.equal(contentRows("Nej."));
        });

        it("the change is staged on the invariant property, not on Danish", () => {
            expect(tools.changes[0].culture).to.equal(undefined);
        });

        it("the Danish answer in the open page holds the suggested value", () => {
            expect(valueAt(page.getPropertyValue("contentRows"), danishAnswer.path, "answer")).to.equal(
                "Ja, det er open source.",
            );
        });

        it("Apply reports it applied", () => {
            expect(result.applied).to.equal(true);
        });
    });
});

describe("Feature: the value request names the field's own language", () => {
    describe("Scenario: a split view has both languages open and the field is Danish", () => {
        let body: ReturnType<typeof ApplySuggestionModule.placeValueRequestBody>;

        beforeEach(async () => {
            const { placeValueRequestBody } = await loadApply();
            const workspace = {
                getContentTypeUnique: () => "type-1",
                getName: () => "Page",
                splitView: {
                    getActiveVariants: () => [
                        { culture: "en-US", segment: null },
                        { culture: "da", segment: null },
                    ],
                },
            };
            body = placeValueRequestBody({
                host: document.createElement("div") as never,
                workspace: workspace as never,
                place: { ...faqAnswer, culture: "da" },
                rootValue: {},
                path: [{ propertyAlias: "contentRows", elementKey: "faq-block" }],
                propertyAlias: "answer",
                value: "Ja.",
            });
        });

        it("the request's variant is Danish", () => {
            expect(body.variant.culture).to.equal("da");
        });

        it("the document's variants list holds Danish only", () => {
            expect(body.documentMetadata.variants).to.deep.equal([{ culture: "da", segment: null }]);
        });
    });
});
