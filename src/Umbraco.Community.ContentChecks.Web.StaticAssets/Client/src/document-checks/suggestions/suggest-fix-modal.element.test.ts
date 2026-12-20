// SF8: Read a suggestion in a modal
import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { UmbModalManagerContext } from "@umbraco-cms/backoffice/modal";
import "../components/checks-row.element.js";
import type { CcChecksRowElement } from "../components/checks-row.element.js";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
// Type-only: erased at build, so this file loads before the modal exists. The modal itself is
// imported in each scenario's beforeEach.
import type { CcSuggestFixModalElement } from "./suggest-fix-modal.element.js";
import { documentChecksManifests } from "../manifests.js";
import type { CcSuggestFixRequest } from "../components/checks-row.element.js";
import { openSuggestFixModal } from "./open-suggest-fix-modal.js";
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
        instruction?: string;
        level?: "danger" | "warning";
        unique?: string;
        values?: Array<[alias: string, open: unknown, saved?: unknown]>;
    } = {},
): Promise<Opened> {
    await import("./suggest-fix-modal.element.js");
    const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
    const page = new FakeDocumentWorkspace(host, options.unique);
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
            instruction: options.instruction,
            level: options.level,
        },
    });
    host.appendChild(modal);
    await modal.updateComplete;
    // The request goes out once the modal has read the page's structure; a modal that can't ask shows why.
    await waitUntil(
        () => repository.requests.length > 0 || !modal.shadowRoot?.textContent?.includes("Writing a suggestion"),
    );
    return { modal, repository, modalContext };
}

/** Lets the modal draw the repository's answer. */
async function answer(opened: Opened, result: FakeSuggestionResult) {
    opened.repository.respond(result);
    await new Promise((resolve) => setTimeout(resolve));
    await opened.modal.updateComplete;
}

const text = (opened: Opened) => opened.modal.shadowRoot!.textContent ?? "";
/** The Close button is the first of the modal's actions, whatever strings are loaded. */
const closeButton = (opened: Opened) =>
    opened.modal.shadowRoot!.querySelector<HTMLElement>('uui-button[slot="actions"]')!;
const button = (opened: Opened, name: string) => findButton(opened.modal.shadowRoot!, name);

describe("Feature: read a suggestion in a modal", () => {
    before(async () => {
        await loadTranslations();
    });

    describe("Scenario: opening sends the request", () => {
        describe("from a row's Suggest a fix button", () => {
            let manager: UmbModalManagerContext;

            beforeEach(async () => {
                const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
                manager = new UmbModalManagerContext(host);
                umbExtensionsRegistry.registerMany(
                    documentChecksManifests.filter(
                        (m) => m.type === "modal" && !umbExtensionsRegistry.isRegistered(m.alias),
                    ),
                );
                // The Checks tab does this for the row's event.
                host.addEventListener("cc-suggest-fix", (event) =>
                    openSuggestFixModal(host, (event as CustomEvent<CcSuggestFixRequest>).detail),
                );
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

            it("clicking it opens the Suggest a fix modal for that place", () => {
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

            it("the request carries the open page's value of the field", () => {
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

            it("the request carries the open page's whole Content Rows value", () => {
                expect(opened.repository.requests[0]?.rootValue).to.deep.equal(contentRows("Yes, any time."));
            });
        });
    });

    describe("Scenario: the To fix line has a dot in the row's colour", () => {
        const dot = (opened: Opened) => opened.modal.shadowRoot!.querySelector(".fixline .dot")!;
        const instruction = "Shorten the search description to 160 characters";

        it("a Must fix row's dot is danger", async () => {
            expect(dot(await openModal({ instruction, level: "danger" })).classList.contains("danger")).to.equal(true);
        });

        it("a Suggestions row's dot is warning", async () => {
            expect(dot(await openModal({ instruction, level: "warning" })).classList.contains("warning")).to.equal(
                true,
            );
        });

        it("a dot with no level says neither", async () => {
            const { classList } = dot(await openModal({ instruction }));
            expect(classList.contains("danger") || classList.contains("warning")).to.equal(false);
        });

        it("no instruction means no To fix line", async () => {
            expect((await openModal({ level: "danger" })).modal.shadowRoot!.querySelector(".fixline")).to.equal(null);
        });
    });

    describe("Scenario: a request in flight shows waiting text", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
        });

        it('Suggested reads "Writing a suggestion"', () => {
            expect(text(opened)).to.contain("Writing a suggestion");
        });
    });

    describe("Scenario: Apply waits for the request", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
        });

        it("Apply is disabled", () => {
            expect(button(opened, "Apply")?.hasAttribute("disabled")).to.equal(true);
        });
    });

    describe("Scenario: a suggestion is shown", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it("Current holds the field's value", () => {
            expect(text(opened)).to.contain("An old description");
        });

        it("Suggested holds the response's display value", () => {
            expect(text(opened)).to.contain("A new description");
        });

        it("Checked lists what the value fixes", () => {
            expect(text(opened)).to.contain("Shorten the search description to 160 characters");
        });
    });

    describe("Scenario: Apply is ready once a suggestion is shown", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it("Apply is enabled", () => {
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

        it('the box heading reads "Content › Content Rows › FAQ: Pricing questions › Can I cancel any time? › Answer"', () => {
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

        it('the label reads "Current (not saved yet)"', () => {
            expect(text(opened)).to.contain("Current (not saved yet)");
        });
    });

    describe("Scenario: another field of the same block list was edited, not this one", () => {
        let opened: Opened;

        beforeEach(async () => {
            const saved = contentRows("Yes, any time.");
            const open = blockList({
                key: "faq-block",
                values: [
                    {
                        alias: "items",
                        value: blockList(
                            { key: "faq-cancel", values: [{ alias: "answer", value: "Yes, any time." }] },
                            { key: "faq-other", values: [{ alias: "answer", value: "Edited elsewhere" }] },
                        ),
                    },
                ],
            });
            opened = await openModal({ place: faqAnswer, values: [["contentRows", open, saved]] });
        });

        it("the label reads Current, not Current (not saved yet)", () => {
            expect(text(opened)).to.not.contain("not saved yet");
        });
    });

    describe("Scenario: the block field itself was edited and its keys are in another order", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal({
                place: faqAnswer,
                values: [["contentRows", contentRows("Edited, not saved"), contentRows("Yes, any time.")]],
            });
        });

        it('the label reads "Current (not saved yet)"', () => {
            expect(text(opened)).to.contain("Current (not saved yet)");
        });
    });

    describe("Scenario: the page has no key to ask about", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal({ unique: "" });
        });

        it("no request is sent", () => {
            expect(opened.repository.requests).to.have.length(0);
        });

        it("Suggested says suggestions aren't available", () => {
            expect(text(opened)).to.contain("Suggestions aren't available for this field.");
        });
    });

    describe("Scenario: Try another", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
            (button(opened, "Try another") as HTMLElement).click();
            await waitUntil(() => opened.repository.requests.length === 2);
        });

        it("a new request is sent with the shown suggestion in earlierSuggestions", () => {
            expect(opened.repository.requests[1]?.earlierSuggestions).to.deep.equal(["A new description"]);
        });
    });

    describe("Scenario: a rich text suggestion containing a script tag", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, {
                data: suggested({
                    value: { markup: "<p>A new description</p>", blocks: null },
                    displayValue: "<p>A new description</p><script>window.hacked = true</script>",
                }),
            });
        });

        it("the script is not in the page", () => {
            expectNone(opened.modal.shadowRoot!.querySelector("script"));
        });
    });

    describe("Scenario: the AI notice shows with a suggestion", () => {
        let opened: Opened;

        beforeEach(async () => {
            opened = await openModal();
            await answer(opened, { data: suggested() });
        });

        it("the uai-disclosure-notice is shown", () => {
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

            it('Suggested reads "No suggestion. This needs facts only you know: who said the quote."', () => {
                expect(text(opened)).to.contain("No suggestion. This needs facts only you know: who said the quote.");
            });
        });

        for (const [ending, reason] of [
            ["a question mark", "Who is the author?"],
            ["an exclamation mark", "The author is missing!"],
            ["an ellipsis", "The author is missing..."],
        ]) {
            describe(`Scenario: the AI declines with a reason that ends in ${ending}`, () => {
                let opened: Opened;

                beforeEach(async () => {
                    opened = await openModal();
                    await answer(opened, {
                        data: suggested({ status: "Declined", value: null, displayValue: null, fixed: [], reason }),
                    });
                });

                it("the reason is shown as written, with nothing added", () => {
                    expect(text(opened).replace(/\s+/g, " ")).to.contain(`know: ${reason} `);
                });
            });
        }

        describe("Scenario: the AI declines with a reason that ends in a full stop", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, {
                    data: suggested({
                        status: "Declined",
                        value: null,
                        displayValue: null,
                        fixed: [],
                        reason: "Please provide the author's name.",
                    }),
                });
            });

            it("the reason ends in one full stop", () => {
                const line = text(opened).replace(/\s+/g, " ");
                expect(line).to.contain("Please provide the author's name.");
                expect(line).to.not.contain("..");
            });

            it("the info icon is not shrunk by a long line", () => {
                const rules = [...opened.modal.shadowRoot!.adoptedStyleSheets].flatMap((sheet) =>
                    [...sheet.cssRules].filter((rule): rule is CSSStyleRule => rule instanceof CSSStyleRule),
                );
                const rule = rules.find((r) => r.selectorText.includes(".status uui-icon"));
                expect(rule?.style.getPropertyValue("flex-shrink")).to.equal("0");
            });
        });

        describe("Scenario: the AI provider fails (502)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 502, category: "Transient" } });
            });

            it('Suggested reads "Couldn\'t write a suggestion"', () => {
                expect(text(opened)).to.contain("Couldn't write a suggestion");
            });
        });

        describe("Scenario: the field's only problems are checked after saving (NotReCheckable)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, {
                    data: suggested({
                        status: "NotReCheckable",
                        value: null,
                        displayValue: null,
                        fixed: [],
                        notReChecked: ["Add alt text to the image"],
                    }),
                });
            });

            it("the line shows once", () => {
                expect(text(opened).split("Checked after you save: Add alt text to the image")).to.have.length(2);
            });

            it("only Close shows", () => {
                expect(opened.modal.shadowRoot!.querySelectorAll('uui-button[slot="actions"]')).to.have.length(1);
            });
        });

        describe("Scenario: a variant field with no language to check it in (NotReCheckable, nothing waits for Save)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, {
                    data: suggested({ status: "NotReCheckable", value: null, displayValue: null, fixed: [] }),
                });
            });

            it("Suggested says a language is needed", () => {
                expect(text(opened)).to.contain("no language was given to check a suggestion in");
            });

            it('it does not say "Checked after you save"', () => {
                expect(text(opened)).to.not.contain("Checked after you save");
            });
        });

        describe("Scenario: a provider failure can be retried", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 502, category: "Transient" } });
            });

            it("a Try again button shows", () => {
                expect(button(opened, "Try again")).to.not.equal(null);
            });
        });

        describe("Scenario: the rate limit is reached (429, Retry-After: 40)", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                await answer(opened, { error: { status: 429, retryAfterSeconds: 40 } });
            });

            it("Suggested says to try again in 40 seconds", () => {
                expect(text(opened)).to.contain(
                    "You've asked for 10 suggestions in the last minute. Try again in 40 seconds.",
                );
            });
        });

        describe("Scenario: Close while a request is in flight", () => {
            let opened: Opened;

            beforeEach(async () => {
                opened = await openModal();
                closeButton(opened).click();
                await opened.modal.updateComplete;
            });

            it("the request is cancelled", () => {
                expect(opened.repository.signals[0]?.aborted).to.equal(true);
            });
        });
    });
});
