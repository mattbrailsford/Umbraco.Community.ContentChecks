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
                    .steps=${[step("b1", "Image block", "Image: ${ caption }")]}
                    .getPropertyValue=${() => ({ contentData: [{ key: "b1", values: [] }] })}></cc-block-label>`,
            );
            const render = label.shadowRoot!.querySelector("umb-ufm-render")!;
            render.dispatchEvent(new CustomEvent("umb-ufm-resolved", { detail: { text: "Image:" } }));
            await label.updateComplete;
            expect(squash(label.shadowRoot!.querySelector("span")!.textContent)).to.equal("Image block");
            expect(render.hasAttribute("hidden")).to.equal(true);
        });

        it("shows the rendered label when it is usable", async () => {
            const label = await fixture<CcBlockLabelElement>(
                html`<cc-block-label
                    .steps=${[step("b1", "Image block", "Image: ${ caption }")]}
                    .getPropertyValue=${() => ({ contentData: [{ key: "b1", values: [] }] })}></cc-block-label>`,
            );
            const render = label.shadowRoot!.querySelector("umb-ufm-render")!;
            render.dispatchEvent(new CustomEvent("umb-ufm-resolved", { detail: { text: "Image: Team photo" } }));
            await label.updateComplete;
            expect(label.shadowRoot!.querySelector("span")).to.equal(null);
            expect(render.hasAttribute("hidden")).to.equal(false);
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

describe("T16d: no text under 12px in the Checks view", () => {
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
