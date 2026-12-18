import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import "./checks-details.element.js";
import { loadTranslations } from "../../test-utils/load-translations.js";
import type { CcChecksDetailsElement } from "./checks-details.element.js";
import { toResultRows } from "../document-checks-results.server.data-source.js";
import type { ContentCheckAggregateReportEntry, ContentCheckCriterionResult } from "../../api/types.gen.js";

const names = new Map([["k1", { checkTypeName: "Images", policyName: "Page markup policy" }]]);

function criterion(alias: string, name: string, status: ContentCheckCriterionResult["status"]) {
    return { alias, name, status, message: `${name} ${status}`, targets: [] } as ContentCheckCriterionResult;
}

function topic(criteria: ContentCheckCriterionResult[]): ContentCheckAggregateReportEntry {
    return {
        path: [],
        entry: {
            checkTypeAlias: "images",
            checkKey: "k1",
            requirementLevel: "Mandatory",
            notEvaluatedPolicy: "FailOpen",
            elapsed: "00:00:00",
            result: { status: "Warn", message: "topic", criteria },
        },
    } as ContentCheckAggregateReportEntry;
}

async function open(entries: ContentCheckAggregateReportEntry[]) {
    const source = { read: async () => ({ data: toResultRows(entries, names) }) };
    const element = await fixture<CcChecksDetailsElement>(
        html`<cc-checks-details .contentKey=${"doc-1"} .source=${source}></cc-checks-details>`,
    );
    await waitUntil(() => element.shadowRoot?.querySelector("uui-table, .toggle, .note"));
    const toggle = element.shadowRoot!.querySelector<HTMLButtonElement>(".toggle");
    toggle?.click();
    await element.updateComplete;
    return Array.from(element.shadowRoot!.querySelectorAll("uui-table-row")).map((row) => row.textContent ?? "");
}

// S12: Criterion results in the Checks view
describe("checks-details", () => {
    before(loadTranslations);

    describe("happy path", () => {
        // AC4. Given an Images result with one `Warn` criterion
        describe("given a topic with one warning criterion", () => {
            // When Show details opens
            it('a row reads "Images › Not placeholder text" with its place and message', async () => {
                const warn = criterion("not-placeholder", "Not placeholder text", "Warn");
                warn.targets = [
                    {
                        propertyAlias: "image",
                        path: [{ propertyAlias: "contentRows", elementKey: "e1", index: 0 }],
                        element: { locator: "l", snippet: 'img[src="/a.jpg"]' },
                    },
                ];
                const rows = await open([topic([warn, criterion("a", "A", "Pass")])]);
                const row = rows.find((text) => text.includes("Images › Not placeholder text"));
                expect(row).to.be.a("string");
                expect(row).to.contain("contentRows #0 › image");
                expect(row).to.contain("Not placeholder text Warn");
                expect(row).to.contain('img[src="/a.jpg"]');
            });

            it("a page-head target reads Page", async () => {
                const warn = criterion("t", "Title", "Warn");
                warn.targets = [{ propertyAlias: "" }];
                const rows = await open([topic([warn])]);
                expect(rows.find((text) => text.includes("Images › Title"))).to.contain("Page");
            });
        });

        // AC5. Given an Images result with 6 passing criteria
        describe("given a topic with six passing criteria", () => {
            // When Show details opens
            it('one row reads "All 6 other criteria passed"', async () => {
                const criteria = [
                    criterion("w", "Warned", "Warn"),
                    ...[1, 2, 3, 4, 5, 6].map((n) => criterion(`p${n}`, `P${n}`, "Pass")),
                    criterion("na", "Skipped", "NotApplicable"),
                ];
                const rows = await open([topic(criteria)]);
                expect(rows.filter((text) => text.includes("All 6 other criteria passed"))).to.have.length(1);
                expect(rows).to.have.length(2);
            });

            it('one row reads "All 6 criteria passed" when none failed', async () => {
                const rows = await open([topic([1, 2, 3, 4, 5, 6].map((n) => criterion(`p${n}`, `P${n}`, "Pass")))]);
                expect(rows).to.have.length(1);
                expect(rows[0]).to.contain("All 6 criteria passed");
            });
        });
    });

    describe("sad path", () => {
        // AC7. Given a Required property result
        describe("given a non-topic check", () => {
            // When Show details opens
            it("a topic whose criteria are all not applicable shows its own single row", async () => {
                const entry = topic([criterion("a", "A", "NotApplicable"), criterion("b", "B", "NotApplicable")]);
                entry.entry.result.status = "NotApplicable";
                entry.entry.result.message = "Nothing to check";
                const rows = await open([entry]);
                expect(rows).to.have.length(1);
                expect(rows[0]).to.contain("Nothing to check");
            });

            it("it shows one row, as before", async () => {
                const entry = topic([]);
                entry.entry.result = { status: "Pass", message: "'title' has a value.", targets: [] };
                const rows = await open([entry]);
                expect(rows).to.have.length(1);
                expect(rows[0]).to.contain("'title' has a value.");
                expect(rows[0]).not.to.contain("›");
            });
        });
    });
});
