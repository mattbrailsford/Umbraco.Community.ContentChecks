import { expect, fixture, html } from "@open-wc/testing";
import "@umbraco-cms/backoffice/components";
import type { CheckTypeResponseModel } from "../../../api/types.gen.js";
import "./check-type-picker-modal.element.js";
import type { ContentChecksCheckTypePickerModalElement } from "./check-type-picker-modal.element.js";

const checkType = (alias: string, icon: string): CheckTypeResponseModel => ({
    alias,
    name: `Name of ${alias}`,
    description: "d",
    icon,
    cost: "Free",
    kind: "Deterministic",
});

describe("check type picker modal", () => {
    it("shows each check type's own icon beside its name", async () => {
        const element = await fixture<ContentChecksCheckTypePickerModalElement>(
            html`<content-checks-check-type-picker-modal
                .data=${{ checkTypes: [checkType("images", "icon-picture"), checkType("links", "icon-link")] }}>
            </content-checks-check-type-picker-modal>`,
        );
        await element.updateComplete;

        const icons = Array.from(element.shadowRoot!.querySelectorAll("uui-ref-node umb-icon")).map((i) =>
            i.getAttribute("name"),
        );
        expect(icons).to.deep.equal(["icon-picture", "icon-link"]);
    });
});
