// SF8: Read a suggestion in a modal
import { expect, fixture, html } from "@open-wc/testing";
import { UmbModalManagerContext } from "@umbraco-cms/backoffice/modal";
import "../components/checks-row.element.js";
import type { CcChecksRowElement } from "../components/checks-row.element.js";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
// Type-only: erased at build, so this file loads before the modal exists. The modal itself is
// imported in each scenario's beforeEach, which Mocha doesn't run for a pending spec.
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
    type FakeSuggestionResult,
    type SuggestTestHostElement,
} from "../../test-utils/suggest-fix-fakes.js";

type SuggestablePlace = CheckSummaryPlace & { culture: string | null; segment: string | null; canSuggest: boolean };

const searchDescription: SuggestablePlace = {
    propertyAlias: "metaDescription",
    path: [],
    culture: null,
    segment: null,
    canSuggest: true,
};

// An FAQ answer two blocks deep: Content Rows > FAQ block > FAQ item > Answer.
const faqAnswer: SuggestablePlace = {
    propertyAlias: "answer",
    path: [
        { propertyAlias: "contentRows", elementKey: "faq-block", fallbackLabel: "FAQ: Pricing questions" },
        { propertyAlias: "items", elementKey: "faq-cancel", fallbackLabel: "Can I cancel any time?" },
    ],
    culture: null,
    segment: null,
    canSuggest: true,
};

const contentRows = (answer: string) =>
    blockList({
        key: "faq-block",
        values: [
            {
                alias: "items",
                value: blockList({ key: "faq-cancel", values: [{ alias: "answer", value: answer }] }),
            },
        ],
    });

interface Opened {
    modal: CcSuggestFixModalElement;
    repository: FakeSuggestionRepository;
    modalContext: FakeModalContext;
}

/**
 * Opens the modal the way the Checks tab does: on a host with the open page, with the token's data
 * (the row's `where`, the place and the field's name). The repository is replaced so the spec decides
 * each answer.
 */
async function openModal(
    options: {
        place?: SuggestablePlace;
        where?: string[];
        fieldName?: string;
        values?: Array<[alias: string, open: unknown, saved?: unknown]>;
    } = {},
): Promise<Opened> {
    await import("./suggest-fix-modal.element.js");
    const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
    const page = new FakeDocumentWorkspace(host);
    for (const [alias, open, saved] of options.values ?? [["metaDescription", "An old description"]]) {
        page.setValues(alias, open, saved ?? open);
    }
    const repository = new FakeSuggestionRepository();
    const modalContext = new FakeModalContext();
    const modal = document.createElement("cc-suggest-fix-modal") as CcSuggestFixModalElement;
    Object.assign(modal, {
        repository,
        applyTools: new FakeSuggestionApplyTools(),
        modalContext,
        data: {
            place: options.place ?? searchDescription,
            where: options.where ?? ["SEO"],
            fieldName: options.fieldName ?? "Search description",
        },
    });
    host.appendChild(modal);
    await modal.updateComplete;
    return { modal, repository, modalContext };
}

/** Lets the modal draw the repository's answer. */
async function answer(opened: Opened, result: FakeSuggestionResult) {
    opened.repository.respond(result);
    await new Promise((resolve) => setTimeout(resolve));
    await opened.modal.updateComplete;
}

const text = (opened: Opened) => opened.modal.shadowRoot!.textContent ?? "";
const button = (opened: Opened, name: string) => findButton(opened.modal.shadowRoot!, name);

describe("Feature: read a suggestion in a modal", () => {
    before(loadTranslations);

    describe("Scenario: opening sends the request", () => {
        describe("from a row's Suggest a fix button", () => {
            let manager: UmbModalManagerContext;

            beforeEach(async () => {
                const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
                manager = new UmbModalManagerContext(host);
                const item: CheckSummaryItem = {
                    key: "row",
                    instruction: "Shorten the search description to 160 characters",
                    where: ["SEO", "Search description"],
                    places: [searchDescription],
                    isWholePage: false,
                    namesBlock: false,
                };
                const row = document.createElement("cc-checks-row") as CcChecksRowElement;
                row.item = item;
                host.appendChild(row);
                await row.updateComplete;
                (findButton(row.shadowRoot!, "Suggest a fix") as HTMLElement).click();
                await new Promise((resolve) => setTimeout(resolve));
            });

            it.skip("pending: clicking it opens the Suggest a fix modal for that place", () => {
                expect((openModals(manager)[0]?.data as { place?: unknown } | undefined)?.place).to.equal(
                    searchDescription,
                );
            });
        });

        describe("for a field on the page", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal({ values: [["metaDescription", "Edited, not saved", "An old description"]] });
            });

            it.skip("pending: the request carries the open page's value of the field", () => {
                expect(opened.repository.requests[0]?.rootValue).to.equal("Edited, not saved");
            });
        });

        describe("for an FAQ answer two blocks deep", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal({
                    place: faqAnswer,
                    values: [["contentRows", contentRows("Yes, any time.")]],
                });
            });

            it.skip("pending: the request carries the open page's whole Content Rows value", () => {
                expect(opened.repository.requests[0]?.rootValue).to.deep.equal(contentRows("Yes, any time."));
            });
        });
    });

    describe("Scenario: a request in flight shows waiting text", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
        });

        it.skip('pending: Suggested reads "Writing a suggestion"', () => {
            expect(text(opened)).to.contain("Writing a suggestion");
        });
    });

    describe("Scenario: Apply waits for the request", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
        });

        it.skip("pending: Apply is disabled", () => {
            expect(button(opened, "Apply")?.hasAttribute("disabled")).to.equal(true);
        });
    });

    describe("Scenario: a suggestion is shown", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it.skip("pending: Current holds the field's value", () => {
            expect(text(opened)).to.contain("An old description");
        });

        it.skip("pending: Suggested holds the response's display value", () => {
            expect(text(opened)).to.contain("A new description");
        });

        it.skip("pending: Checked lists what the value fixes", () => {
            expect(text(opened)).to.contain("Shorten the search description to 160 characters");
        });
    });

    describe("Scenario: Apply is ready once a suggestion is shown", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it.skip("pending: Apply is enabled", () => {
            expect(button(opened, "Apply")?.hasAttribute("disabled")).to.equal(false);
        });
    });

    describe("Scenario: the heading says where the field is", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal({
                place: faqAnswer,
                where: ["Content", "Content Rows"],
                fieldName: "Answer",
                values: [["contentRows", contentRows("Yes, any time.")]],
            });
        });

        it.skip('pending: the box heading reads "Content › Content Rows › FAQ: Pricing questions › Can I cancel any time? › Answer"', () => {
            expect(opened.modal.shadowRoot!.querySelector("uui-box")?.getAttribute("headline")).to.equal(
                "Content › Content Rows › FAQ: Pricing questions › Can I cancel any time? › Answer",
            );
        });
    });

    describe("Scenario: the field's value in the open page differs from the saved one", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal({ values: [["metaDescription", "Edited, not saved", "An old description"]] });
        });

        it.skip('pending: the label reads "Current (not saved yet)"', () => {
            expect(text(opened)).to.contain("Current (not saved yet)");
        });
    });

    describe("Scenario: Try another", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
            (button(opened, "Try another") as HTMLElement).click();
            await opened.modal.updateComplete;
        });

        it.skip("pending: a new request is sent with the shown suggestion in earlierSuggestions", () => {
            expect(opened.repository.requests[1]?.earlierSuggestions).to.deep.equal(["A new description"]);
        });
    });

    describe("Scenario: a rich text suggestion containing a script tag", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, {
                data: suggested({ displayValue: "<p>A new description</p><script>window.hacked = true</script>" }),
            });
        });

        it.skip("pending: the script is not in the page", () => {
            expectNone(opened.modal.shadowRoot!.querySelector("script"));
        });
    });

    describe("Scenario: the AI notice shows with a suggestion", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it.skip("pending: the uai-disclosure-notice is shown", () => {
            expect(opened.modal.shadowRoot!.querySelector("uai-disclosure-notice")).to.not.equal(null);
        });
    });

    describe("sad path", () => {
        describe("Scenario: the AI declines", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, {
                    data: suggested({
                        status: "Declined",
                        value: null,
                        displayValue: null,
                        fixed: [],
                        reason: "who said the quote",
                    }),
                });
            });

            it.skip('pending: Suggested reads "No suggestion. This needs facts only you know: who said the quote."', () => {
                expect(text(opened)).to.contain("No suggestion. This needs facts only you know: who said the quote.");
            });
        });

        describe("Scenario: the AI provider fails (502)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 502, category: "Transient" } });
            });

            it.skip('pending: Suggested reads "Couldn\'t write a suggestion"', () => {
                expect(text(opened)).to.contain("Couldn't write a suggestion");
            });
        });

        describe("Scenario: a provider failure can be retried", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 502, category: "Transient" } });
            });

            it.skip("pending: a Try again button shows", () => {
                expect(button(opened, "Try again")).to.not.equal(null);
            });
        });

        describe("Scenario: the rate limit is reached (429, Retry-After: 40)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 429, retryAfterSeconds: 40 } });
            });

            it.skip("pending: Suggested says to try again in 40 seconds", () => {
                expect(text(opened)).to.contain(
                    "You've asked for 10 suggestions in the last minute. Try again in 40 seconds.",
                );
            });
        });

        describe("Scenario: Close while a request is in flight", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                (button(opened, "Close") as HTMLElement).click();
                await opened.modal.updateComplete;
            });

            it.skip("pending: the request is cancelled", () => {
                expect(opened.repository.signals[0]?.aborted).to.equal(true);
            });
        });
    });
});
