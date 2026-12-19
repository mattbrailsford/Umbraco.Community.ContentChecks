import { expect } from "@open-wc/testing";
import type { CheckSummaryPlace } from "../document-checks-summary.types.js";
import { topVariantOf } from "./suggest-fix-value.js";

const place = (overrides: Partial<CheckSummaryPlace> = {}): CheckSummaryPlace => ({
    propertyAlias: "answer",
    path: [{ propertyAlias: "contentRows", propertyName: "Content Rows", elementKey: "b1", fallbackLabel: "FAQ" }],
    culture: "da",
    canSuggest: true,
    ...overrides,
});

const structure = (
    property: { variesByCulture: boolean; variesBySegment: boolean } | undefined,
    contentType = { byCulture: true, bySegment: true },
) => ({
    structure: {
        getVariesByCulture: () => contentType.byCulture,
        getVariesBySegment: () => contentType.bySegment,
        getPropertyStructureByAlias: async () => property,
    },
});

describe("Feature: which variant the page holds a field's top-level property on", () => {
    describe("Scenario: the property varies by culture", () => {
        it("the field's own language, even when the page has no value there yet", async () => {
            const variant = await topVariantOf(structure({ variesByCulture: true, variesBySegment: false }), place());
            expect(variant.culture).to.equal("da");
        });
    });

    describe("Scenario: the property is shared by every language", () => {
        it("the invariant variant, though the field is Danish", async () => {
            const variant = await topVariantOf(structure({ variesByCulture: false, variesBySegment: false }), place());
            expect(variant.culture).to.equal(null);
        });
    });

    describe("Scenario: the content type does not vary though the property type says it does", () => {
        it("the invariant variant", async () => {
            const variant = await topVariantOf(
                structure({ variesByCulture: true, variesBySegment: false }, { byCulture: false, bySegment: false }),
                place(),
            );
            expect(variant.culture).to.equal(null);
        });
    });

    describe("Scenario: the property varies by segment", () => {
        it("the field's segment", async () => {
            const variant = await topVariantOf(
                structure({ variesByCulture: false, variesBySegment: true }),
                place({ segment: "vip" }),
            );
            expect(variant.segment).to.equal("vip");
        });
    });

    describe("Scenario: the structure has no such property", () => {
        it("the field's own variant", async () => {
            const variant = await topVariantOf(structure(undefined), place());
            expect(variant.culture).to.equal("da");
        });
    });
});
