// SF7: See a Suggest button on a failing field
import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import "./checks-row.element.js";
import type { CcChecksRowElement } from "./checks-row.element.js";
import type { CheckSummaryItem, CheckSummaryPlace } from "../document-checks-summary.types.js";
import { umbLocalizationManager } from "@umbraco-cms/backoffice/localization-api";
import { findButtons } from "../../test-utils/find-button.js";
import { loadTranslations } from "../../test-utils/load-translations.js";

const place = (canSuggest: boolean, elementKey?: string): CheckSummaryPlace => ({
    propertyAlias: elementKey ? "answer" : "metaDescription",
    path: elementKey ? [{ propertyAlias: "contentRows", elementKey, fallbackLabel: `FAQ ${elementKey}` }] : [],
    culture: undefined,
    segment: undefined,
    canSuggest,
});

const row = (places: CheckSummaryPlace[]): CheckSummaryItem => ({
    key: "row",
    instruction: "Shorten the search description to 160 characters",
    where: ["SEO", "Search description"],
    places,
    isWholePage: false,
    namesBlock: false,
});

const suggestButtons = (element: CcChecksRowElement) => findButtons(element.shadowRoot!, "Suggest a fix");

describe("Feature: a Suggest button on a failing field", () => {
    before(async () => {
        await loadTranslations();
        // The strings reach the localization manager a moment after loadLanguage resolves.
        await waitUntil(() => umbLocalizationManager.localizations.get("en")?.["contentChecksActions_suggestAFix"]);
    });

    describe("Scenario: a one-place row whose place can be suggested", () => {
        let element: CcChecksRowElement;

        beforeEach(async () => {
            element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${row([place(true)])}></cc-checks-row>`,
            );
        });

        it("the row has a Suggest a fix button", () => {
            expect(suggestButtons(element)).to.have.length(1);
        });
    });

    describe("Scenario: an expanded merged row whose 2 places can both be suggested", () => {
        let element: CcChecksRowElement;

        beforeEach(async () => {
            element = await fixture<CcChecksRowElement>(
                html`<cc-checks-row .item=${row([place(true, "faq-1"), place(true, "faq-2")])}></cc-checks-row>`,
            );
            element.shadowRoot!.querySelector<HTMLElement>(".summary")!.click();
            await element.updateComplete;
        });

        it("each place has its own Suggest a fix button", () => {
            expect(suggestButtons(element)).to.have.length(2);
        });
    });

    describe("sad path", () => {
        describe("Scenario: a place that can't be suggested", () => {
            let element: CcChecksRowElement;

            beforeEach(async () => {
                element = await fixture<CcChecksRowElement>(
                    html`<cc-checks-row .item=${row([place(false)])}></cc-checks-row>`,
                );
            });

            it("it has no Suggest a fix button", () => {
                expect(suggestButtons(element)).to.have.length(0);
            });
        });
    });
});
