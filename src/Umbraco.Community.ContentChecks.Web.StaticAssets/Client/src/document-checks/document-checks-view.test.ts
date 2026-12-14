import { expect, fixture, html } from "@open-wc/testing";
import type { CheckSummaryItem, CheckSummaryStep } from "./document-checks-summary.types.js";
import "./components/block-label.element.js";
import "./components/checks-foot.element.js";
import "./components/checks-panel.element.js";
import "./components/checks-row.element.js";
import "./components/checks-status-card.element.js";
import type { CcBlockLabelElement } from "./components/block-label.element.js";
import type { CcChecksFootElement } from "./components/checks-foot.element.js";
import type { CcChecksPanelElement } from "./components/checks-panel.element.js";
import type { CcChecksRowElement } from "./components/checks-row.element.js";
import type { CcChecksStatusCardElement } from "./components/checks-status-card.element.js";
import { resolveBlockValues } from "./components/block-label-values.js";
import { countPlaces } from "./summary-counts.js";

const row = (overrides: Partial<CheckSummaryItem> = {}): CheckSummaryItem => ({
    key: "row",
    checkKey: "check",
    checkTypeAlias: "test",
    instruction: "Do something",
    where: [],
    places: [],
    isWholePage: true,
    ...overrides,
});

const place = (path: CheckSummaryStep[] = [], tabAlias?: string) => ({
    propertyAlias: "author",
    tabAlias,
    path,
});

const step = (elementKey: string, fallbackLabel: string, labelTemplate?: string): CheckSummaryStep => ({
    propertyAlias: "contentRows",
    elementKey,
    fallbackLabel,
    labelTemplate,
});

const blockList = (...blocks: Array<{ key: string; values: Array<{ alias: string; value?: unknown }> }>) => ({
    contentData: blocks,
});

describe("VIEW-1: the Checks view shows what to fix", () => {
    describe("AC1: the card says how many things to fix", () => {
        it("reads 'Fix 4 things before you publish' for 4 must-fix places", async () => {
            const card = await fixture<CcChecksStatusCardElement>(
                html`<cc-checks-status-card .mustFixCount=${4} .suggestionCount=${4}></cc-checks-status-card>`,
            );
            expect(card.shadowRoot!.querySelector(".headline")!.textContent!.trim()).to.equal(
                "Fix 4 things before you publish",
            );
        });

        it("counts the rows, not the places, for suggestions: the card gets the row count", async () => {
            const card = await fixture<CcChecksStatusCardElement>(
                html`<cc-checks-status-card .mustFixCount=${4} .suggestionCount=${4}></cc-checks-status-card>`,
            );
            expect(card.shadowRoot!.querySelector(".meta")!.textContent).to.contain("There are also 4 suggestions.");
        });

        it("counts each place of a merged row, and a whole-page row once", () => {
            const merged = row({ isWholePage: false, places: [place(), place()] });
            expect(countPlaces([merged, row(), row({ isWholePage: false, places: [place()] })])).to.equal(4);
        });
    });

    describe("AC2: rows show instruction and where", () => {
        it("shows the instruction with 'SEO › Search description' underneath", async () => {
            const element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${row({
                        instruction: "Shorten the search description to 160 characters",
                        where: ["SEO", "Search description"],
                        isWholePage: false,
                        places: [place()],
                    })}></cc-checks-row>`,
            );
            expect(element.shadowRoot!.querySelector(".instruction")!.textContent).to.equal(
                "Shorten the search description to 160 characters",
            );
            expect(element.shadowRoot!.querySelector(".meta")!.textContent!.replace(/\s+/g, " ").trim()).to.equal(
                "SEO › Search description",
            );
        });
    });

    describe("AC4: block names inside a row's where", () => {
        it("draws the block entries of a one-place row with the block label, each with its own steps", async () => {
            const faq = step("faq", "Pricing questions");
            const inner = { ...step("q1", "Can I cancel any time?"), propertyAlias: "items" };
            const element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${row({
                        where: ["Content", "Content rows", "Pricing questions", "Items", "Can I cancel any time?"],
                        isWholePage: false,
                        places: [place([faq, inner], "content")],
                    })}></cc-checks-row>`,
            );
            const labels = [...element.shadowRoot!.querySelectorAll<CcBlockLabelElement>("cc-block-label")];
            expect(labels.map((l) => l.steps.map((x) => x.elementKey))).to.deep.equal([["faq"], ["faq", "q1"]]);
            expect(element.shadowRoot!.querySelector(".meta")!.textContent!.replace(/\s+/g, " ")).to.contain(
                "Content › Content rows › ",
            );
        });

        it("draws no block label for a field on the page itself", async () => {
            const element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${row({ where: ["SEO", "Search description"], isWholePage: false, places: [place([], "seo")] })}></cc-checks-row>`,
            );
            expect(element.shadowRoot!.querySelectorAll("cc-block-label").length).to.equal(0);
        });

        it("keeps a merged row's where as plain text", async () => {
            const element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${row({
                        where: ["Content", "Testimonials"],
                        isWholePage: false,
                        places: [place([step("a", "A")], "content"), place([step("b", "B")], "content")],
                    })}></cc-checks-row>`,
            );
            expect(element.shadowRoot!.querySelectorAll("cc-block-label").length).to.equal(0);
        });
    });

    describe("AC3: rows have no buttons", () => {
        it("draws no button in a row, even a merged one", async () => {
            const element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${row({ isWholePage: false, places: [place(), place()] })}></cc-checks-row>`,
            );
            expect(element.shadowRoot!.querySelectorAll("uui-button, button, a").length).to.equal(0);
        });
    });

    describe("AC4: block names use the block label", () => {
        const steps = [step("b1", "Sofie", "**Testimonial:** ${ author }")];
        const doc = { contentRows: blockList({ key: "b1", values: [{ alias: "author", value: "Sofie Brandt" }] }) };

        it("feeds the label template and the block's current values to the UFM renderer", async () => {
            const label = await fixture<CcBlockLabelElement>(
                html`<cc-block-label
                    .steps=${steps}
                    .getPropertyValue=${(alias: string) => doc[alias as keyof typeof doc]}></cc-block-label>`,
            );
            const ufm = label.shadowRoot!.querySelector("umb-ufm-render") as
                (HTMLElement & { markdown?: string; value?: unknown }) | null;
            expect(ufm?.markdown).to.equal("**Testimonial:** ${ author }");
            expect(ufm?.value).to.deep.equal({ author: "Sofie Brandt" });
        });

        it("reads nested blocks through each block before it", () => {
            const nested = {
                contentRows: blockList({
                    key: "faq",
                    values: [
                        {
                            alias: "items",
                            value: JSON.stringify(
                                blockList({ key: "q1", values: [{ alias: "question", value: "Q?" }] }),
                            ),
                        },
                    ],
                }),
            };
            const values = resolveBlockValues(
                (alias) => nested[alias as keyof typeof nested],
                [
                    { propertyAlias: "contentRows", elementKey: "faq" },
                    { propertyAlias: "items", elementKey: "q1" },
                ],
            );
            expect(values).to.deep.equal({ question: "Q?" });
        });
    });

    describe("AC5: the foot shows passed and not checked", () => {
        it("reads '61 other checks look good' and '1 couldn't be checked right now.'", async () => {
            const foot = await fixture<CcChecksFootElement>(
                html`<cc-checks-foot .passedCount=${61} .notEvaluatedCount=${1}></cc-checks-foot>`,
            );
            const lines = [...foot.shadowRoot!.querySelectorAll(".line")].map((l) =>
                l.textContent!.replace(/\s+/g, " ").trim(),
            );
            expect(lines).to.deep.equal(["61 other checks look good", "1 couldn't be checked right now."]);
        });
    });

    describe("AC6: an empty list hides its panel", () => {
        it("draws no box for a panel with no rows", async () => {
            const panel = await fixture<CcChecksPanelElement>(
                html`<cc-checks-panel heading="Must fix" .items=${[]}></cc-checks-panel>`,
            );
            expect(panel.shadowRoot!.querySelector("uui-box")).to.equal(null);
        });
    });

    describe("AC7: the card says there's nothing to fix", () => {
        it("reads 'No must-fix problems' with the suggestion count", async () => {
            const card = await fixture<CcChecksStatusCardElement>(
                html`<cc-checks-status-card .mustFixCount=${0} .suggestionCount=${2}></cc-checks-status-card>`,
            );
            expect(card.shadowRoot!.querySelector(".headline")!.textContent!.trim()).to.equal("No must-fix problems");
            expect(card.shadowRoot!.querySelector(".meta")!.textContent).to.contain("2 suggestions");
        });
    });

    describe("AC8: fallback name shows until the label renders", () => {
        it("shows the block's fallbackLabel when nothing has rendered", async () => {
            const label = await fixture<CcBlockLabelElement>(
                html`<cc-block-label .steps=${[step("b1", "Sofie Brandt", "{umbValue: author}")]}></cc-block-label>`,
            );
            expect(label.shadowRoot!.textContent!.trim()).to.equal("Sofie Brandt");
        });
    });

    describe("AC9: the foot says when publishing is blocked", () => {
        it("adds 'Publishing is blocked until this can be checked.' to the couldn't-be-checked line", async () => {
            const foot = await fixture<CcChecksFootElement>(
                html`<cc-checks-foot .passedCount=${0} .notEvaluatedCount=${1} blocksPublish></cc-checks-foot>`,
            );
            expect(foot.shadowRoot!.querySelector(".line")!.textContent!.replace(/\s+/g, " ").trim()).to.equal(
                "1 couldn't be checked right now. Publishing is blocked until this can be checked.",
            );
        });
    });
});
