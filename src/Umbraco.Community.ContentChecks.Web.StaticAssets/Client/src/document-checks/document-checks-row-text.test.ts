import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import "@umbraco-cms/backoffice/external/uui";
import type { CheckSummaryItem, CheckSummaryStep } from "./document-checks-summary.types.js";
import "./components/block-label.element.js";
import "./components/checks-details.element.js";
import "./components/checks-foot.element.js";
import "./components/checks-panel.element.js";
import "./components/checks-row.element.js";
import "./components/checks-status-card.element.js";
import type { CcBlockLabelElement } from "./components/block-label.element.js";
import type { CcChecksRowElement } from "./components/checks-row.element.js";
import type { CcChecksPanelElement } from "./components/checks-panel.element.js";
import { isUsableBlockLabel } from "./components/block-label-text.js";
import { CcDocumentChecksWorkspaceViewElement } from "./document-checks-workspace-view.element.js";
import { CcChecksStatusCardElement } from "./components/checks-status-card.element.js";
import { CcChecksFootElement } from "./components/checks-foot.element.js";
import { CcChecksDetailsElement } from "./components/checks-details.element.js";
import { CcChecksPanelElement as PanelClass } from "./components/checks-panel.element.js";
import { CcChecksRowElement as RowClass } from "./components/checks-row.element.js";

const step = (elementKey: string, fallbackLabel: string, labelTemplate?: string): CheckSummaryStep => ({
    propertyAlias: "faq",
    elementKey,
    fallbackLabel,
    labelTemplate,
});

const item = (overrides: Partial<CheckSummaryItem> = {}): CheckSummaryItem => ({
    key: "row",
    instruction: "Add an answer",
    where: ["Pricing", "FAQ", "Pricing questions"],
    isWholePage: false,
    namesBlock: false,
    places: [{ propertyAlias: "answer", tabAlias: "pricing", path: [step("a", "Pricing questions")] }],
    ...overrides,
});

/**
 * Plays the label renderer's answer. The real renderer is registered here too and answers on its own
 * (with no text, as no UFM processors are loaded), so an answer may already be in: then this does nothing.
 */
const resolveLabel = (label: CcBlockLabelElement, text: string) =>
    label
        .shadowRoot!.querySelector("umb-ufm-render")
        ?.dispatchEvent(new CustomEvent("umb-ufm-resolved", { detail: { text } }));

/** Sets the label to the state a usable answer leaves it in (the real renderer can't give one here). */
const answerUsable = async (label: CcBlockLabelElement) => {
    (label as unknown as { _verdict: string })._verdict = "usable";
    await label.updateComplete;
};

const squash = (text: string | null) => (text ?? "").replace(/\s+/g, " ").trim();

describe("T16d: row text reads like the mockup", () => {
    describe("a row inside one block finishes with the block's label in quotes", () => {
        it("reads 'Add an answer to “Pricing questions”' and draws the label with the block label", async () => {
            const row = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${item({ namesBlock: true })}></cc-checks-row>`,
            );
            const instruction = row.shadowRoot!.querySelector(".instruction")!;
            const label = instruction.querySelector<CcBlockLabelElement>("cc-block-label")!;
            expect(squash(instruction.textContent)).to.equal("Add an answer to “”");
            expect(label.steps.map((x) => x.elementKey)).to.deep.equal(["a"]);
            expect(squash(label.shadowRoot!.textContent)).to.equal("Pricing questions");
        });

        it("adds nothing to a row that isn't an open sentence", async () => {
            const row = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${item({ namesBlock: false })}></cc-checks-row>`,
            );
            expect(squash(row.shadowRoot!.querySelector(".instruction")!.textContent)).to.equal("Add an answer");
        });

        it("adds nothing to a row about a field on the page itself", async () => {
            const row = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${item({ namesBlock: true, places: [{ propertyAlias: "meta", path: [] }] })}></cc-checks-row>`,
            );
            expect(squash(row.shadowRoot!.querySelector(".instruction")!.textContent)).to.equal("Add an answer");
        });
    });

    describe("a block label that isn't usable never shows", () => {
        for (const [text, usable] of [
            ["Pricing questions", true],
            ["Testimonial: Sofie", true],
            ["Image:", false],
            ["Image: ", false],
            ["", false],
            ["FAQ: [No heading]", false],
            ["Pricing [2026]", true],
            ["Q&A [draft] overview", true],
            ["[HIDDEN]", false],
            ["heading != '' ? heading : '[No heading]'", false],
            ["$settings.hide == '1' ? '[HIDDEN]' : ''", false],
        ] as const) {
            it(`${usable ? "keeps" : "drops"} "${text}"`, () => {
                expect(isUsableBlockLabel(text)).to.equal(usable);
            });
        }

        it("shows the fallback name (the element type) when the rendered label is only a prefix", async () => {
            const label = await fixture<CcBlockLabelElement>(
                html`<cc-block-label
                    .steps=${[step("b1", "Image block", "Image:")]}
                    .getPropertyValue=${() => ({ contentData: [{ key: "b1", values: [] }] })}></cc-block-label>`,
            );
            resolveLabel(label, "Image:");
            await waitUntil(() => !label.shadowRoot!.querySelector("umb-ufm-render"));
            expect(squash(label.shadowRoot!.textContent)).to.equal("Image block");
        });

        it("shows the rendered label when it is usable, and no fallback beside it", async () => {
            const label = await fixture<CcBlockLabelElement>(
                html`<cc-block-label
                    .steps=${[step("b1", "Image block", "Team photo")]}
                    .getPropertyValue=${() => ({ contentData: [{ key: "b1", values: [] }] })}></cc-block-label>`,
            );
            await answerUsable(label);
            expect(label.shadowRoot!.querySelector("umb-ufm-render")).to.not.equal(null);
        });
    });
});

/** Every element under a root, going through shadow roots and the nodes slotted in. */
function* allElements(root: ParentNode): Generator<Element> {
    for (const element of root.querySelectorAll("*")) {
        yield element;
        if (element.shadowRoot) yield* allElements(element.shadowRoot);
    }
}

/** Text that is drawn, with the computed size (px) of the element holding it. */
function textSizes(root: ParentNode): Array<{ text: string; px: number; tag: string }> {
    const found: Array<{ text: string; px: number; tag: string }> = [];
    for (const element of allElements(root)) {
        const own = [...element.childNodes]
            .filter((n) => n.nodeType === Node.TEXT_NODE)
            .map((n) => n.textContent!.trim())
            .join(" ")
            .trim();
        if (!own) continue;
        if (["STYLE", "SCRIPT"].includes(element.tagName)) continue;
        found.push({
            text: own,
            px: parseFloat(getComputedStyle(element).fontSize),
            tag: element.tagName.toLowerCase(),
        });
    }
    return found;
}

/** The text a reader gets: through shadow roots, skipping what is hidden, joined with nothing added. */
function visibleText(node: Node): string {
    if (node.nodeType === Node.TEXT_NODE) return node.textContent ?? "";
    if (!(node instanceof Element) && !(node instanceof ShadowRoot)) return "";
    if (node instanceof Element) {
        if (["STYLE", "SCRIPT"].includes(node.tagName) || node.hasAttribute("hidden")) return "";
        if (getComputedStyle(node).display === "none") return "";
    }
    const children = node instanceof Element && node.shadowRoot ? [node.shadowRoot] : [...node.childNodes];
    return children.map(visibleText).join("");
}

describe("T16d: the quotes hug the block label and no raw expression reaches the page", () => {
    const blockRow = (labelStep: CheckSummaryStep) =>
        item({ namesBlock: true, places: [{ propertyAlias: "answer", tabAlias: "pricing", path: [labelStep] }] });

    it("reads exactly “Image Row” inside the quotes, no padding", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row .item=${blockRow(step("a", "Image Row"))}></cc-checks-row>`,
        );
        expect(visibleText(row.shadowRoot!.querySelector(".instruction")!)).to.equal("Add an answer to “Image Row”");
    });

    it("keeps the quotes tight after a usable rendered label", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row
                .item=${blockRow(step("a", "Image block", "FAQ"))}
                .getPropertyValue=${() => ({ contentData: [{ key: "a", values: [] }] })}></cc-checks-row>`,
        );
        const label = row.shadowRoot!.querySelector<CcBlockLabelElement>("cc-block-label")!;
        await answerUsable(label);
        // The renderer's own text is drawn inside its shadow DOM; here it has none, so only the quotes show.
        expect(visibleText(row.shadowRoot!.querySelector(".instruction")!)).to.equal("Add an answer to “”");
    });

    for (const raw of ["heading != '' ? heading : '[No heading]'", "$settings.hide == '1' ? '[HIDDEN]' : ''"]) {
        it(`never leaves "${raw}" in the DOM text`, async () => {
            const row = await fixture<CcChecksRowElement>(
                html`<cc-checks-row
                    .item=${blockRow(step("a", "Image block", raw))}
                    .getPropertyValue=${() => ({ contentData: [{ key: "a", values: [] }] })}></cc-checks-row>`,
            );
            const label = row.shadowRoot!.querySelector<CcBlockLabelElement>("cc-block-label")!;
            resolveLabel(label, raw);
            await waitUntil(() => !label.shadowRoot!.querySelector("umb-ufm-render"));
            const everything = [...allElements(row.shadowRoot!)].map((e) => e.shadowRoot?.textContent ?? "").join("");
            for (const leak of ["[No heading]", "[HIDDEN]", "!=", "=="]) expect(everything).to.not.contain(leak);
            expect(visibleText(row.shadowRoot!.querySelector(".instruction")!)).to.equal(
                "Add an answer to “Image block”",
            );
        });
    }
});

describe("T16d: no text under 12px in the Checks view", () => {
    it("has UUI's small text size loaded as 12px, so the measuring below means something", () => {
        expect(getComputedStyle(document.documentElement).getPropertyValue("--uui-type-small-size").trim()).to.equal(
            "12px",
        );
    });

    it("measures the card, both panels (one row open, with guidance), the foot, a UUI badge and the details table", async () => {
        const merged = item({
            key: "merged",
            instruction: "Add an icon to 2 cards",
            guidance: "Cards need an icon.",
            places: [
                { propertyAlias: "icon", path: [step("c1", "Card")], advice: "Pick an icon." },
                { propertyAlias: "icon", path: [step("c2", "Card")], advice: "Pick an icon." },
            ],
        });
        const view = await fixture<HTMLElement>(html`
            <div style="width: 1600px">
                <cc-checks-status-card
                    .mustFixCount=${3}
                    .suggestionCount=${2}
                    .totalCount=${60}></cc-checks-status-card>
                <cc-checks-panel
                    heading="Must fix"
                    tone="danger"
                    .items=${[merged, item({ namesBlock: true })]}></cc-checks-panel>
                <cc-checks-panel heading="Suggestions" tone="warning" .items=${[item()]}></cc-checks-panel>
                <cc-checks-foot .passedCount=${61} .notEvaluatedCount=${1} .canShowDetails=${true}></cc-checks-foot>
                <uui-badge color="danger">3</uui-badge>
                <cc-checks-details
                    .contentKey=${"doc-1"}
                    .source=${{
                        read: async () => ({
                            data: [
                                {
                                    checkType: "Required property",
                                    policyName: "Page",
                                    checkName: "Title",
                                    where: "Page",
                                    level: "Mandatory",
                                    status: "Fail",
                                    message: "'title' has no value.",
                                },
                            ],
                        }),
                    }}></cc-checks-details>
            </div>
        `);

        const panels = [...view.querySelectorAll<CcChecksPanelElement>("cc-checks-panel")];
        const row = panels[0].shadowRoot!.querySelector<HTMLElement>("cc-checks-row")!;
        const summary = row.shadowRoot!.querySelector<HTMLElement>(".summary")!;
        summary.click();
        await (row as CcChecksRowElement).updateComplete;
        const guidance = row.shadowRoot!.querySelector<HTMLElement>(".guidance-toggle")!;
        guidance.click();
        await (row as CcChecksRowElement).updateComplete;
        const details = view.querySelector<CcChecksDetailsElement>("cc-checks-details")!;
        await waitUntil(() => details.shadowRoot!.querySelector("uui-table"));

        const sizes = textSizes(view);
        // Sanity: the walk reached the card, rows, places, guidance, foot, badge and table cells.
        const joined = sizes.map((s) => s.text).join(" | ");
        for (const expected of [
            "Must fix",
            "Add an icon to 2 cards",
            "Pick an icon.",
            "Cards need an icon.",
            "61 other checks",
            "3",
            "Required property",
        ]) {
            expect(joined, `the walk should have found "${expected}"`).to.contain(expected);
        }
        const tooSmall = sizes.filter((s) => s.px < 12);
        expect(tooSmall, JSON.stringify(tooSmall)).to.deep.equal([]);
    });
});

describe("T16d: the Checks view uses the full width", () => {
    it("draws a panel as wide as the space it is given", async () => {
        const host = await fixture<HTMLElement>(html`
            <div style="width: 1600px">
                <cc-checks-panel heading="Must fix" tone="danger" .items=${[item()]}></cc-checks-panel>
            </div>
        `);
        expect(host.querySelector("cc-checks-panel")!.getBoundingClientRect().width).to.equal(1600);
    });

    it("puts no max-width on the view, the card, the panels, the rows, the foot or the details", () => {
        for (const element of [
            CcDocumentChecksWorkspaceViewElement,
            CcChecksStatusCardElement,
            PanelClass,
            RowClass,
            CcChecksFootElement,
            CcChecksDetailsElement,
        ]) {
            // The shared text styles (UmbTextStyles) hold UUI's own rules, such as a quote block's max-width.
            const styles = [element.styles ?? []].flat(Infinity) as Array<{ cssText?: string }>;
            const css = styles
                .map((s) => s.cssText ?? "")
                .filter((text) => !text.includes(".uui-h1"))
                .join("\n");
            expect(css, element.name).to.not.match(/max-width/);
        }
    });
});

describe("quote line: which heading, link or image the row is about", () => {
    const place = (quote?: string) => ({ propertyAlias: "body", path: [], quote });

    it("shows a single place's quote under the instruction, in the meta style", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row
                .item=${item({ where: ["Body"], places: [place("“click here” → /pricing")] })}></cc-checks-row>`,
        );
        const quote = row.shadowRoot!.querySelector(".summary .quote.meta")!;
        expect(quote.textContent).to.equal("“click here” → /pricing");
    });

    it("shows no quote line when the place has none", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row .item=${item({ where: ["Body"], places: [place()] })}></cc-checks-row>`,
        );
        expect(row.shadowRoot!.querySelector(".quote")).to.equal(null);
    });

    it("shows each place's quote beside that place in the opened list, and none above it", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row
                .item=${item({
                    key: "merged-quotes",
                    where: [],
                    places: [place("“One”"), place("team-photo.jpg")],
                })}></cc-checks-row>`,
        );
        expect(row.shadowRoot!.querySelector(".quote")).to.equal(null);
        row.shadowRoot!.querySelector<HTMLElement>(".summary")!.click();
        await row.updateComplete;
        const quotes = [...row.shadowRoot!.querySelectorAll(".place .quote")].map((q) => q.textContent);
        expect(quotes).to.deep.equal(["“One”", "team-photo.jpg"]);
    });

    it("renders the quote as text, never as markup", async () => {
        const row = await fixture<CcChecksRowElement>(
            html`<cc-checks-row .item=${item({ where: ["Body"], places: [place("“<b>bold</b>”")] })}></cc-checks-row>`,
        );
        const quote = row.shadowRoot!.querySelector(".quote")!;
        expect(quote.querySelector("b")).to.equal(null);
        expect(quote.textContent).to.equal("“<b>bold</b>”");
    });
});
