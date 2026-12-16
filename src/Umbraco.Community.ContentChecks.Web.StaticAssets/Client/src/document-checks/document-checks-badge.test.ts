import { expect } from "@open-wc/testing";
import type { CheckSummaryItemResponseModel } from "../api/types.gen.js";
import { badgeFromSummary } from "./document-checks-badge.js";

const rows = (count: number): CheckSummaryItemResponseModel[] =>
    Array.from({ length: count }, (_, i) => ({
        key: `row-${i}`,
        checkKey: `check-${i}`,
        checkTypeAlias: "test",
        instruction: "Do something",
        where: [],
        places: [],
        isWholePage: true,
    }));

describe("VIEW-5: the tab badge matches the list", () => {
    describe("AC1: the count is the rows", () => {
        it("shows 7 for 3 Must fix rows and 4 suggestion rows", () => {
            expect(badgeFromSummary({ mustFix: rows(3), suggestions: rows(4) })?.text).to.equal("7");
        });
    });

    describe("AC2: red when anything must be fixed", () => {
        it("is red with at least one Must fix row", () => {
            expect(badgeFromSummary({ mustFix: rows(1), suggestions: rows(2) })?.color).to.equal("invalid");
        });
    });

    describe("AC3: orange for suggestions only", () => {
        it("is orange with no Must fix rows and 2 suggestion rows", () => {
            const badge = badgeFromSummary({ mustFix: [], suggestions: rows(2) });
            expect(badge?.color).to.equal("warning");
            expect(badge?.text).to.equal("2");
        });
    });

    describe("AC4: hidden at zero", () => {
        it("shows no badge for a summary with no rows", () => {
            expect(badgeFromSummary({ mustFix: [], suggestions: [] })).to.equal(undefined);
        });
    });
});
