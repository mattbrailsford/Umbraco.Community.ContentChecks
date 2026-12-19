import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import { sendKeys } from "@web/test-runner-commands";
import type { CheckSummaryItem, CheckSummaryStep } from "./document-checks-summary.types.js";
import "./components/block-label.element.js";
import "./components/checks-details.element.js";
import "./components/checks-foot.element.js";
import "./components/checks-panel.element.js";
import "./components/checks-row.element.js";
import "./components/checks-status-card.element.js";
import type { CcBlockLabelElement } from "./components/block-label.element.js";
import type { CcChecksDetailsElement } from "./components/checks-details.element.js";
import type { CheckResultRow } from "./document-checks-results.types.js";
import type { CcChecksFootElement } from "./components/checks-foot.element.js";
import type { CcChecksPanelElement } from "./components/checks-panel.element.js";
import type { CcChecksRowElement } from "./components/checks-row.element.js";
import type { CcChecksStatusCardElement } from "./components/checks-status-card.element.js";
import { resolveBlockValues } from "./components/block-label-values.js";
import { countPlaces } from "./summary-counts.js";
import { expectNone } from "../test-utils/expect-none.js";
import { loadTranslations } from "../test-utils/load-translations.js";

const row = (overrides: Partial<CheckSummaryItem> = {}): CheckSummaryItem => ({
    key: "row",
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
            const lines = [...foot.shadowRoot!.querySelectorAll(".line .text")].map((l) =>
                l.textContent!.replace(/\s+/g, " ").trim(),
            );
            expect(lines).to.deep.equal(["61 other checks look good", "1 couldn't be checked right now."]);
        });
    });

    describe("AC5a: the foot says skipped checks will run later", () => {
        it("reads '1 more check will run once the must-fix items are fixed.' for one skipped check", async () => {
            const foot = await fixture<CcChecksFootElement>(
                html`<cc-checks-foot .passedCount=${0} .skippedCount=${1}></cc-checks-foot>`,
            );
            expect(foot.shadowRoot!.querySelector(".line .text")!.textContent!.replace(/\s+/g, " ").trim()).to.equal(
                "1 more check will run once the must-fix items are fixed.",
            );
        });
    });

    describe("VIEW-4 AC9: the skipped line names must-fix checks and carries the blocked note", () => {
        const skippedLine = async (props: {
            skipped: number;
            mandatory?: number;
            blocks?: boolean;
            notEvaluated?: number;
            blocksNotEvaluated?: boolean;
        }) => {
            const foot = await fixture<CcChecksFootElement>(
                html`<cc-checks-foot
                    .passedCount=${0}
                    .skippedCount=${props.skipped}
                    .skippedMandatoryCount=${props.mandatory ?? 0}
                    .notEvaluatedCount=${props.notEvaluated ?? 0}
                    ?blocksPublishFromSkipped=${props.blocks ?? false}
                    ?blocksPublishFromNotEvaluated=${props.blocksNotEvaluated ?? false}></cc-checks-foot>`,
            );
            return [...foot.shadowRoot!.querySelectorAll(".line .text")].map((l) =>
                l.textContent!.replace(/\s+/g, " ").trim(),
            );
        };

        it("counts the must-fix ones when only some are", async () => {
            expect(await skippedLine({ skipped: 2, mandatory: 1 })).to.deep.equal([
                "2 more checks, 1 of them must-fix, will run once the must-fix items are fixed.",
            ]);
        });

        it("says '1 more must-fix check' for a single must-fix check", async () => {
            expect(await skippedLine({ skipped: 1, mandatory: 1 })).to.deep.equal([
                "1 more must-fix check will run once the must-fix items are fixed.",
            ]);
        });

        it("keeps the plain wording when none are must-fix", async () => {
            expect(await skippedLine({ skipped: 2 })).to.deep.equal([
                "2 more checks will run once the must-fix items are fixed.",
            ]);
        });

        it("ends the skipped line with the blocked note when skipped checks are the cause", async () => {
            expect(await skippedLine({ skipped: 2, mandatory: 1, blocks: true })).to.deep.equal([
                "2 more checks, 1 of them must-fix, will run once the must-fix items are fixed. Publishing is blocked until these can be checked.",
            ]);
        });

        it("leaves the couldn't-be-checked line without a note when skipped checks are the only cause", async () => {
            expect(await skippedLine({ skipped: 2, notEvaluated: 1, blocks: true })).to.deep.equal([
                "2 more checks will run once the must-fix items are fixed. Publishing is blocked until these can be checked.",
                "1 couldn't be checked right now.",
            ]);
        });

        it("puts the note on the couldn't-be-checked line when that is the only cause", async () => {
            expect(await skippedLine({ skipped: 2, notEvaluated: 1, blocksNotEvaluated: true })).to.deep.equal([
                "2 more checks will run once the must-fix items are fixed.",
                "1 couldn't be checked right now. Publishing is blocked until this can be checked.",
            ]);
        });
    });

    describe("AC6: an empty list hides its panel", () => {
        it("draws no box for a panel with no rows", async () => {
            const panel = await fixture<CcChecksPanelElement>(
                html`<cc-checks-panel heading="Must fix" .items=${[]}></cc-checks-panel>`,
            );
            expectNone(panel.shadowRoot!.querySelector("uui-box"));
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
                html`<cc-checks-foot
                    .passedCount=${0}
                    .notEvaluatedCount=${1}
                    blocksPublishFromNotEvaluated></cc-checks-foot>`,
            );
            expect(foot.shadowRoot!.querySelector(".line .text")!.textContent!.replace(/\s+/g, " ").trim()).to.equal(
                "1 couldn't be checked right now. Publishing is blocked until this can be checked.",
            );
        });
    });
});

describe("VIEW-2: merged rows expand to list their places", () => {
    before(loadTranslations);

    const merged = (overrides: Partial<CheckSummaryItem> = {}) =>
        row({
            key: `merged-${Math.random()}`,
            isWholePage: false,
            where: ["Content", "Testimonials"],
            places: [
                { ...place([step("b1", "Great product")]), advice: "Say what changed." },
                { ...place([step("b2", "Easy to use")]), advice: "Name the task." },
                { ...place([step("b3", "Testimonial 5")]), advice: "Add what it helped with." },
            ],
            ...overrides,
        });
    const draw = (item: CheckSummaryItem) =>
        fixture<CcChecksRowElement>(html`<cc-checks-row .item=${item}></cc-checks-row>`);
    const summaryOf = (element: CcChecksRowElement) => element.shadowRoot!.querySelector<HTMLElement>(".summary")!;
    const placesOf = (element: CcChecksRowElement) => element.shadowRoot!.querySelectorAll(".place");

    describe("AC1: merged rows start closed", () => {
        it("shows '3 places'", async () => {
            const element = await draw(merged());
            expect(element.shadowRoot!.querySelector(".toggle")!.textContent).to.contain("3 places");
        });

        it("hides the places", async () => {
            const element = await draw(merged());
            expect(placesOf(element).length).to.equal(0);
        });

        it("marks the row as collapsed for assistive tech", async () => {
            const element = await draw(merged());
            expect(summaryOf(element).getAttribute("aria-expanded")).to.equal("false");
        });
    });

    describe("AC2: clicking the row opens it", () => {
        it("shows the 3 places", async () => {
            const element = await draw(merged());
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(3);
        });

        it("shows each place's advice", async () => {
            const element = await draw(merged());
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element)[1].textContent).to.contain("Name the task.");
        });

        it("names each block place with the block label", async () => {
            const element = await draw(merged());
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element)[0].querySelector("cc-block-label")).to.not.equal(null);
        });

        it("names a place on the page itself with its field's name", async () => {
            const element = await draw(
                merged({
                    where: ["SEO", "Search description"],
                    places: [place([], "seo"), place([], "seo")],
                }),
            );
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element)[0].textContent).to.contain("Search description");
        });

        it("stays open when a place is clicked", async () => {
            const element = await draw(merged());
            summaryOf(element).click();
            await element.updateComplete;
            placesOf(element)[0].dispatchEvent(new MouseEvent("click", { bubbles: true, composed: true }));
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(3);
        });

        it("closes again on a second click", async () => {
            const element = await draw(merged());
            summaryOf(element).click();
            await element.updateComplete;
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(0);
        });
    });

    describe("AC3: the keyboard works too", () => {
        it("is a focusable button", async () => {
            const element = await draw(merged());
            expect(summaryOf(element).getAttribute("role")).to.equal("button");
            expect(summaryOf(element).getAttribute("tabindex")).to.equal("0");
        });

        it("opens on Enter", async () => {
            const element = await draw(merged());
            summaryOf(element).dispatchEvent(new KeyboardEvent("keydown", { key: "Enter", bubbles: true }));
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(3);
        });

        it("opens on Space", async () => {
            const element = await draw(merged());
            summaryOf(element).dispatchEvent(new KeyboardEvent("keydown", { key: " ", bubbles: true }));
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(3);
        });
    });

    describe("AC4: open rows stay open after Check again", () => {
        it("draws a row open again when it comes back with the same key", async () => {
            const item = merged({ key: "faq-row" });
            const first = await draw(item);
            summaryOf(first).click();
            await first.updateComplete;

            const second = await draw({ ...item });
            expect(placesOf(second).length).to.equal(3);
        });

        it("starts the same row key closed on a different document", async () => {
            const item = merged({ key: "shared-check-key" });
            const first = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${item} .openScope=${"doc-a"}></cc-checks-row>`,
            );
            summaryOf(first).click();
            await first.updateComplete;

            const other = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${{ ...item }} .openScope=${"doc-b"}></cc-checks-row>`,
            );
            expect(placesOf(other).length).to.equal(0);
        });

        it("keeps a row closed that was never opened", async () => {
            const second = await draw(merged({ key: "never-opened" }));
            expect(placesOf(second).length).to.equal(0);
        });
    });

    describe("AC5: single and whole-page rows don't expand", () => {
        it("has no places toggle on a one-place row", async () => {
            const element = await draw(merged({ places: [place([step("b1", "Great product")])] }));
            expectNone(element.shadowRoot!.querySelector(".toggle"));
            expect(summaryOf(element).hasAttribute("role")).to.equal(false);
        });

        it("has no places toggle on a whole-page row", async () => {
            const element = await draw(merged({ isWholePage: true, places: [place(), place()] }));
            expectNone(element.shadowRoot!.querySelector(".toggle"));
        });

        it("does not open on click", async () => {
            const element = await draw(merged({ places: [place([step("b1", "Great product")])] }));
            summaryOf(element).click();
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(0);
        });
    });

    describe("What's checked: guidance shows inline", () => {
        const withGuidance = (overrides: Partial<CheckSummaryItem> = {}) =>
            merged({ guidance: "Every card needs an icon.", ...overrides });
        const guidanceButton = (element: CcChecksRowElement) =>
            element.shadowRoot!.querySelector<HTMLButtonElement>(".guidance-toggle")!;

        it("has no toggle on a row without guidance", async () => {
            const element = await draw(merged());
            expectNone(element.shadowRoot!.querySelector(".guidance-toggle"));
        });

        it("is labelled What's checked", async () => {
            const element = await draw(withGuidance());
            expect(guidanceButton(element).textContent!.trim()).to.equal("What's checked");
        });

        it("starts collapsed", async () => {
            const element = await draw(withGuidance());
            expectNone(element.shadowRoot!.querySelector(".guidance"));
            expect(guidanceButton(element).getAttribute("aria-expanded")).to.equal("false");
        });

        it("shows the guidance under the row when clicked", async () => {
            const element = await draw(withGuidance());
            guidanceButton(element).click();
            await element.updateComplete;
            expect(element.shadowRoot!.querySelector(".guidance")!.textContent).to.contain("Every card needs an icon.");
        });

        it("is a real button, so Enter and Space work natively", async () => {
            const element = await draw(withGuidance());
            expect(guidanceButton(element).tagName).to.equal("BUTTON");
        });

        it("does not toggle the places", async () => {
            const element = await draw(withGuidance());
            guidanceButton(element).click();
            await element.updateComplete;
            expect(placesOf(element).length).to.equal(0);
        });

        it("works on a single-place row too", async () => {
            const element = await draw(withGuidance({ places: [place([step("b1", "Great product")])] }));
            guidanceButton(element).click();
            await element.updateComplete;
            expect(element.shadowRoot!.querySelector(".guidance")).to.not.equal(null);
        });
    });
});

describe("VIEW-4: the details table", () => {
    before(loadTranslations);

    const rows: CheckResultRow[] = [
        {
            checkType: "Required property",
            policyName: "Home policy",
            checkName: "title",
            where: "Page",
            level: "Mandatory",
            status: "Pass",
            message: "'title' has a value.",
        },
        {
            checkType: "Rubric (AI-judged)",
            where: "contentRows #2 › quote",
            level: "Recommended",
            status: "Fail",
            message: "Scored 0.12 against a threshold of 0.70.",
        },
    ];

    const draw = async (result: { data?: CheckResultRow[]; error?: unknown }) => {
        const element = await fixture<CcChecksDetailsElement>(
            html`<cc-checks-details
                .contentKey=${"doc-1"}
                .source=${{ read: async () => result }}></cc-checks-details>`,
        );
        await waitUntil(
            () => element.shadowRoot!.querySelector("uui-table") || element.shadowRoot!.querySelector(".note"),
        );
        return element;
    };

    describe("AC2: a table of every result", () => {
        it("has the columns Result, Level, Check and Where", async () => {
            const element = await draw({ data: rows });
            const heads = [...element.shadowRoot!.querySelectorAll("uui-table-head-cell")].map((c) => c.textContent);
            expect(heads).to.deep.equal(["Result", "Level", "Check", "Where"]);
        });

        it("has a row per result with the status and message first, then the level, the check and where", async () => {
            const element = await draw({ data: rows });
            const cells = [
                ...element.shadowRoot!.querySelectorAll("uui-table-row")[0].querySelectorAll("uui-table-cell"),
            ].map((c) => c.textContent!.replace(/\s+/g, " ").trim());
            expect(cells).to.deep.equal([
                "Fail Scored 0.12 against a threshold of 0.70.",
                "Recommended",
                "Rubric (AI-judged)",
                "contentRows #2 › quote",
            ]);
        });

        it("makes the configured name the main line and the check type the small line", async () => {
            const element = await draw({ data: [{ ...rows[0], status: "Fail", checkName: "FAQ answer required" }] });
            const cell = element.shadowRoot!.querySelectorAll("uui-table-cell")[2];
            expect(cell.querySelector(".name")!.textContent).to.equal("FAQ answer required");
            expect(cell.querySelector(".meta")!.textContent).to.equal("Required property · Home policy");
        });

        it("shows the check type alone as the main line when there is no configured name", async () => {
            const element = await draw({ data: [rows[1]] });
            const cell = element.shadowRoot!.querySelectorAll("uui-table-cell")[2];
            expect(cell.querySelector(".name")!.textContent).to.equal("Rubric (AI-judged)");
            expectNone(cell.querySelector(".meta"));
        });

        const levelCell = async (level: string) => {
            const element = await draw({ data: [{ ...rows[1], level }] });
            const cells = element.shadowRoot!.querySelectorAll("uui-table-cell");
            return { levelCell: cells[1], checkCell: cells[2] };
        };

        const levelCases: [string, string][] = [
            ["Mandatory", "danger"],
            ["Recommended", "warning"],
            ["Optional", "default"],
        ];
        for (const [level, color] of levelCases) {
            it(`shows ${level} as a secondary ${color} tag in the Level column`, async () => {
                const { levelCell: cell } = await levelCell(level);
                const tag = cell.querySelector("uui-tag.level")!;
                expect(tag.getAttribute("look")).to.equal("secondary");
                expect(tag.getAttribute("color")).to.equal(color);
                expect(tag.textContent).to.equal(level);
            });
        }

        it("colours only Optional with the backoffice selected colour", async () => {
            const element = await draw({
                data: [
                    { ...rows[1], level: "Optional" },
                    { ...rows[1], level: "Mandatory" },
                ],
            });
            element.style.setProperty("--uui-color-selected-standalone", "rgb(1, 2, 3)");
            const tags = element.shadowRoot!.querySelectorAll("uui-table-cell.level-cell uui-tag.level");
            const colors = Array.from(tags).map((t) => ({ text: t.textContent, color: getComputedStyle(t).color }));
            expect(colors.find((c) => c.text === "Optional")!.color).to.equal("rgb(1, 2, 3)");
            expect(colors.find((c) => c.text === "Mandatory")!.color).to.not.equal("rgb(1, 2, 3)");
        });

        it("puts no level tag in the check cell", async () => {
            const { checkCell } = await levelCell("Mandatory");
            expectNone(checkCell.querySelector("uui-tag"));
        });

        describe("T16f: the Result pills are solid", () => {
            const pill = async (status: CheckResultRow["status"]) => {
                const element = await draw({
                    data: [
                        { ...rows[1], status: "Fail" },
                        { ...rows[1], status },
                    ],
                });
                const show = element.shadowRoot!.querySelector<HTMLButtonElement>("button.toggle");
                if (show) {
                    show.click();
                    await element.updateComplete;
                }
                const tags = element.shadowRoot!.querySelectorAll("uui-table-row uui-table-cell uui-tag:not(.level)");
                return tags[tags.length - 1];
            };
            const cases: [CheckResultRow["status"], string, string][] = [
                ["Pass", "positive", "Pass"],
                ["Fail", "danger", "Fail"],
                ["Warn", "warning", "Warn"],
            ];
            it("shows Not checked as a placeholder (dotted) pill", async () => {
                const tag = await pill("NotEvaluated");
                expect(tag.getAttribute("look")).to.equal("placeholder");
                expect(tag.textContent).to.equal("Not checked");
            });
            it("keeps Not applicable a plain pill, not a placeholder", async () => {
                const tag = await pill("NotApplicable");
                expect(tag.getAttribute("look")).to.equal("primary");
            });
            for (const [status, color, label] of cases) {
                it(`shows ${status} as a solid ${color} pill reading '${label}'`, async () => {
                    const tag = await pill(status);
                    expect(tag.getAttribute("look")).to.equal("primary");
                    expect(tag.getAttribute("color")).to.equal(color);
                    expect(tag.textContent).to.equal(label);
                });
            }
        });

        it("says so when there are no results", async () => {
            const element = await draw({ data: [] });
            expectNone(element.shadowRoot!.querySelector("uui-table"));
            expect(element.shadowRoot!.querySelector(".note")!.textContent).to.equal("No results to show.");
        });

        it("says so when the results can't be read", async () => {
            const element = await draw({ error: new Error("no") });
            expectNone(element.shadowRoot!.querySelector("uui-table"));
            expect(element.shadowRoot!.querySelector(".note")!.textContent).to.contain("couldn't load the details");
        });
    });

    describe("AC3: the table has no box round it", () => {
        it("draws no box and no heading", async () => {
            const element = await draw({ data: rows });
            expectNone(element.shadowRoot!.querySelector("uui-box"));
            expectNone(element.shadowRoot!.querySelector("h1, h2, h3, [slot=headline]"));
        });
    });
});

describe("T16e: the details table puts the weight on failures", () => {
    before(loadTranslations);

    const row = (
        status: CheckResultRow["status"],
        level: string,
        checkType: string,
        checkName?: string,
    ): CheckResultRow => ({ checkType, checkName, where: "Page", level, status, message: `${checkType} message` });

    const draw = async (data: CheckResultRow[]) => {
        const element = await fixture<CcChecksDetailsElement>(
            html`<cc-checks-details
                .contentKey=${"doc-1"}
                .source=${{ read: async () => ({ data }) }}></cc-checks-details>`,
        );
        await waitUntil(() => element.shadowRoot!.querySelector("uui-table, .toggle"));
        return element;
    };
    const names = (element: CcChecksDetailsElement) =>
        [...element.shadowRoot!.querySelectorAll("uui-table-row")].map(
            (r) => r.querySelectorAll("uui-table-cell")[2].querySelector(".name")!.textContent,
        );
    const toggle = (element: CcChecksDetailsElement) =>
        element.shadowRoot!.querySelector<HTMLButtonElement>("button.toggle")!;

    const mixed = [
        row("Pass", "Mandatory", "P1"),
        row("NotEvaluated", "Mandatory", "N1"),
        row("Warn", "Optional", "W-opt"),
        row("Fail", "Optional", "F-opt"),
        row("Warn", "Mandatory", "W-man"),
        row("Fail", "Recommended", "F-rec-z"),
        row("Fail", "Mandatory", "F-man"),
        row("Fail", "Recommended", "F-rec-a"),
        row("Pass", "Optional", "P2"),
    ];

    describe("order", () => {
        it("lists Fail, then Warn, then not checked; within each Mandatory, Recommended, Optional, then page order", async () => {
            const element = await draw(mixed);
            expect(names(element)).to.deep.equal(["F-man", "F-rec-z", "F-rec-a", "F-opt", "W-man", "W-opt", "N1"]);
        });

        it("puts a check that is not applicable with the couldn't-be-checked ones, and does not fold it", async () => {
            const element = await draw([
                row("Pass", "Mandatory", "P1"),
                row("NotApplicable", "Mandatory", "NA"),
                row("Warn", "Mandatory", "W"),
            ]);
            expect(names(element)).to.deep.equal(["W", "NA"]);
            expect(toggle(element).textContent!.trim()).to.equal("Show 1 passed check");
        });

        it("sorts an unknown level after Optional", async () => {
            const element = await draw([
                row("Fail", "Custom", "F-custom"),
                row("Fail", "Optional", "F-opt"),
                row("Fail", "Mandatory", "F-man"),
            ]);
            expect(names(element)).to.deep.equal(["F-man", "F-opt", "F-custom"]);
        });

        it("labels each level for a screen reader", async () => {
            const element = await draw([row("Fail", "Recommended", "F"), row("Fail", "Optional", "G")]);
            const labels = [...element.shadowRoot!.querySelectorAll(".level")].map((l) => l.getAttribute("aria-label"));
            expect(labels).to.deep.equal(["Level: Recommended", "Level: Optional"]);
        });

        it("puts passed checks last once they are shown", async () => {
            const element = await draw(mixed);
            toggle(element).click();
            await element.updateComplete;
            expect(names(element).slice(-2)).to.deep.equal(["P1", "P2"]);
        });
    });

    describe("the fold", () => {
        it("hides passed rows behind a 'Show N passed checks' button", async () => {
            const element = await draw(mixed);
            expect(toggle(element).textContent!.trim()).to.equal("Show 2 passed checks");
            expect(toggle(element).getAttribute("aria-expanded")).to.equal("false");
            expect(names(element)).to.not.include("P1");
        });

        it("opens on click, flips its text and sets aria-expanded", async () => {
            const element = await draw(mixed);
            toggle(element).click();
            await element.updateComplete;
            expect(toggle(element).textContent!.trim()).to.equal("Hide passed checks");
            expect(toggle(element).getAttribute("aria-expanded")).to.equal("true");
            expect(names(element)).to.include("P1");
            toggle(element).click();
            await element.updateComplete;
            expect(names(element)).to.not.include("P1");
        });

        it("opens and closes from the keyboard with Enter and Space", async () => {
            const element = await draw(mixed);
            toggle(element).focus();
            await sendKeys({ press: "Enter" });
            await element.updateComplete;
            expect(toggle(element).getAttribute("aria-expanded")).to.equal("true");
            await sendKeys({ press: "Space" });
            await element.updateComplete;
            expect(toggle(element).getAttribute("aria-expanded")).to.equal("false");
        });

        it("draws no table and just the toggle when every check passed", async () => {
            const element = await draw([row("Pass", "Mandatory", "P1")]);
            expectNone(element.shadowRoot!.querySelector("uui-table"));
            expect(toggle(element).textContent!.trim()).to.equal("Show 1 passed check");
        });

        it("draws no toggle when nothing passed", async () => {
            const element = await draw([row("Fail", "Mandatory", "F1")]);
            expectNone(element.shadowRoot!.querySelector("button.toggle"));
        });
    });
});

describe("VIEW-4: the foot's buttons", () => {
    const buttons = (foot: CcChecksFootElement) =>
        [...foot.shadowRoot!.querySelectorAll("uui-button")].map((b) => b.getAttribute("label"));

    it("AC1: puts Show details on the passed line, right-aligned after a spacer", async () => {
        const foot = await fixture<CcChecksFootElement>(
            html`<cc-checks-foot .passedCount=${61} .notEvaluatedCount=${1} canShowDetails></cc-checks-foot>`,
        );
        const passed = foot.shadowRoot!.querySelector(".line")!;
        expect(passed.querySelector("uui-button")!.getAttribute("label")).to.equal("Show details");
        expect(passed.querySelector(".grow")!.nextElementSibling!.tagName).to.equal("UUI-BUTTON");
    });

    it("AC4: has no Show details button unless the user may see it", async () => {
        const foot = await fixture<CcChecksFootElement>(
            html`<cc-checks-foot .passedCount=${61} .notEvaluatedCount=${1}></cc-checks-foot>`,
        );
        expect(buttons(foot)).to.deep.equal(["Try again"]);
    });

    it("says Hide details while the details are open", async () => {
        const foot = await fixture<CcChecksFootElement>(
            html`<cc-checks-foot .passedCount=${61} canShowDetails detailsOpen></cc-checks-foot>`,
        );
        expect(buttons(foot)).to.deep.equal(["Hide details"]);
    });

    it("AC1: gives an admin Show details with no passed text when nothing passed", async () => {
        const foot = await fixture<CcChecksFootElement>(
            html`<cc-checks-foot .passedCount=${0} .notEvaluatedCount=${0} canShowDetails></cc-checks-foot>`,
        );
        expect(buttons(foot)).to.deep.equal(["Show details"]);
        expectNone(foot.shadowRoot!.querySelector(".text"));
    });

    it("AC4: draws nothing when nothing passed and the user can't see details", async () => {
        const foot = await fixture<CcChecksFootElement>(html`<cc-checks-foot .passedCount=${0}></cc-checks-foot>`);
        expectNone(foot.shadowRoot!.querySelector("uui-box"));
    });

    it("VIEW-1 AC9: puts Try again on the couldn't-be-checked line only", async () => {
        const foot = await fixture<CcChecksFootElement>(
            html`<cc-checks-foot
                .passedCount=${61}
                .notEvaluatedCount=${1}
                blocksPublishFromNotEvaluated></cc-checks-foot>`,
        );
        const lines = foot.shadowRoot!.querySelectorAll(".line");
        expectNone(lines[0].querySelector("uui-button"));
        expect(lines[1].querySelector("uui-button")!.getAttribute("label")).to.equal("Try again");
    });

    it("VIEW-1 AC9: draws no Try again when everything could be checked", async () => {
        const foot = await fixture<CcChecksFootElement>(html`<cc-checks-foot .passedCount=${61}></cc-checks-foot>`);
        expect(buttons(foot)).to.deep.equal([]);
    });
});
