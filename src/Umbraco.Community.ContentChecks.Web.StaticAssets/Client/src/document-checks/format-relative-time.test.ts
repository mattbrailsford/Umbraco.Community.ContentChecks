import { expect } from "@open-wc/testing";
import { formatRelativeTime } from "./format-relative-time.js";

describe("VIEW-3: 'Checked ...' on the status card", () => {
    const now = Date.parse("2026-12-14T12:00:00Z");

    it("reads 'now' for a time a few seconds ahead of the browser's clock", () => {
        expect(formatRelativeTime("2026-12-14T12:00:02Z", now)).to.equal("now");
    });

    it("still reads minutes for a time in the past", () => {
        expect(formatRelativeTime("2026-12-14T11:58:00Z", now)).to.equal("2 minutes ago");
    });
});
