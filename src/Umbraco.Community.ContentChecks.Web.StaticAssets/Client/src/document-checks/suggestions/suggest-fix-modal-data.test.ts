import { expect } from "@open-wc/testing";
import type { CheckSummaryItem, CheckSummaryPlace, CheckSummaryStep } from "../document-checks-summary.types.js";
import { suggestFixModalData } from "./suggest-fix-modal-data.js";

const step = (overrides: Partial<CheckSummaryStep> = {}): CheckSummaryStep => ({
    propertyAlias: "contentRows",
    propertyName: "Content Rows",
    elementKey: "faq-block",
    fallbackLabel: "FAQ block",
    ...overrides,
});

const answerPlace = (overrides: Partial<CheckSummaryPlace> = {}): CheckSummaryPlace => ({
    propertyAlias: "answerText",
    fieldName: "Answer",
    tabAlias: "content",
    tabName: "Content",
    path: [step()],
    canSuggest: true,
    ...overrides,
});

const row = (places: CheckSummaryPlace[], where: string[]): CheckSummaryItem => ({
    key: "row",
    instruction: "Add an answer",
    where,
    places,
    isWholePage: false,
    namesBlock: false,
});

describe("Feature: what the Suggest a fix modal is told about a place", () => {
    describe("Scenario: a field inside a block", () => {
        const place = answerPlace();
        const data = suggestFixModalData(row([place], ["Content", "Content Rows", "FAQ block"]), place);

        it("the field's name is the property's own name, not its alias in words", () => {
            expect(data.fieldName).to.equal("Answer");
        });

        it("the heading starts with the tab, then the block property", () => {
            expect(data.where).to.deep.equal(["Content", "Content Rows"]);
        });
    });

    describe("Scenario: a merged row whose places share nothing", () => {
        const place = answerPlace();
        const other = answerPlace({ tabAlias: "seo", tabName: "SEO", path: [step({ propertyName: "Rows" })] });
        const data = suggestFixModalData(row([place, other], []), place);

        it("the heading still has the tab's name", () => {
            expect(data.where[0]).to.equal("Content");
        });

        it("the heading still has the block property's name", () => {
            expect(data.where[1]).to.equal("Content Rows");
        });
    });

    describe("Scenario: an older summary with no names on the place", () => {
        const place = answerPlace({
            fieldName: undefined,
            tabName: undefined,
            path: [step({ propertyName: undefined })],
        });

        it("a merged row's shared names still give the tab", () => {
            expect(suggestFixModalData(row([place, answerPlace()], ["Content"]), place).where[0]).to.equal("Content");
        });

        it("the field's name is its alias in words", () => {
            expect(suggestFixModalData(row([place], ["Content"]), place).fieldName).to.equal("Answer text");
        });

        it("the block property's name is its alias in words", () => {
            expect(suggestFixModalData(row([place], []), place).where).to.deep.equal(["Content rows"]);
        });
    });

    describe("Scenario: a field on the page", () => {
        const place: CheckSummaryPlace = {
            propertyAlias: "metaDescription",
            fieldName: "Search description",
            tabAlias: "seo",
            tabName: "SEO",
            path: [],
            canSuggest: true,
        };

        it("the heading is the tab and the field's name is the property's", () => {
            const data = suggestFixModalData(row([place], ["SEO", "Search description"]), place);
            expect([data.where, data.fieldName]).to.deep.equal([["SEO"], "Search description"]);
        });

        it("without names from the server the row's own names are used", () => {
            const bare = { ...place, fieldName: undefined, tabName: undefined };
            const data = suggestFixModalData(row([bare], ["SEO", "Search description"]), bare);
            expect([data.where, data.fieldName]).to.deep.equal([["SEO"], "Search description"]);
        });
    });
});
