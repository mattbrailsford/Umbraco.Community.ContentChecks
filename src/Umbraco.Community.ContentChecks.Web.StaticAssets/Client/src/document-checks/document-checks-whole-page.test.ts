import { expect, fixture, html, waitUntil } from "@open-wc/testing";
import "@umbraco-cms/backoffice/external/uui";
import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { manifests } from "../manifests.js";
import type { CheckSummaryItem } from "./document-checks-summary.types.js";
import "./components/checks-row.element.js";
import type { CcChecksRowElement } from "./components/checks-row.element.js";

const wholePageItem: CheckSummaryItem = {
    key: "row",
    instruction: "Add one main heading to the page",
    where: [],
    isWholePage: true,
    namesBlock: false,
    places: [],
};

describe("a whole-page row", () => {
    before(() => {
        umbExtensionsRegistry.registerMany(manifests.filter((m) => m.type === "localization"));
        umbLocalizationRegistry.loadLanguage("en");
    });

    it("names its place 'Whole page' from the package's localization", async () => {
        const row = await fixture<CcChecksRowElement>(html`<cc-checks-row .item=${wholePageItem}></cc-checks-row>`);
        const meta = () => row.shadowRoot!.querySelector(".meta")!.textContent!.trim();
        await waitUntil(() => meta() === "Whole page", `the place read "${meta()}"`);
        expect(meta()).to.equal("Whole page");
    });
});
