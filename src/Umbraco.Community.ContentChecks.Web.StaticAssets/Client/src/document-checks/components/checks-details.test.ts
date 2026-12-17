import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import "./checks-details.element.js";
import { loadTranslations } from "../../test-utils/load-translations.js";
import type { CcChecksDetailsElement } from "./checks-details.element.js";

describe("the details table reading results", () => {
    before(loadTranslations);

    it("asks the source for the culture it was given, and again when the culture changes", async () => {
        const calls: Array<string | undefined> = [];
        const source = {
            read: async (_contentKey: string, culture?: string) => {
                calls.push(culture);
                return { data: [] };
            },
        };
        const element = await fixture<CcChecksDetailsElement>(
            html`<cc-checks-details .contentKey=${"doc-1"} .culture=${"en-US"} .source=${source}></cc-checks-details>`,
        );
        await waitUntil(() => calls.length === 1);

        element.culture = "da-DK";
        await waitUntil(() => calls.length === 2);

        expect(calls).to.deep.equal(["en-US", "da-DK"]);
    });
});
