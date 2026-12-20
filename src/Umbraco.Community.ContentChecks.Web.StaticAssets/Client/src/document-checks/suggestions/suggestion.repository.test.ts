// SF8: the rate limit's wait reaches the repository's answer
import { expect, fixture, html } from "@open-wc/testing";
import { SuggestionService } from "../../api/sdk.gen.js";
import type { SuggestTestHostElement } from "../../test-utils/suggest-fix-fakes.js";
import "../../test-utils/suggest-fix-fakes.js";
import { CcSuggestionRepository, type SuggestFixRequest } from "./suggestion.repository.js";

const request: SuggestFixRequest = {
    contentKey: "doc-1",
    culture: null,
    segment: null,
    propertyAlias: "metaDescription",
    path: [],
    rootValue: "",
    earlierSuggestions: [],
};

describe("Feature: the suggestion repository", () => {
    const original = SuggestionService.postSuggestion;
    afterEach(() => {
        SuggestionService.postSuggestion = original;
    });

    const failWith = (status: number, body: unknown, headers: Record<string, string> = {}) => {
        SuggestionService.postSuggestion = (() =>
            Promise.resolve({
                error: body,
                response: new Response(null, { status, headers }),
            })) as unknown as typeof SuggestionService.postSuggestion;
    };

    const ask = async () => {
        const host = await fixture<SuggestTestHostElement>(html`<cc-test-suggest-host></cc-test-suggest-host>`);
        return new CcSuggestionRepository(host).suggest(request);
    };

    describe("Scenario: a 429 with the seconds in the body only", () => {
        it("the error carries the seconds", async () => {
            failWith(429, { retryAfterSeconds: 40 });
            expect((await ask()).error?.retryAfterSeconds).to.equal(40);
        });
    });

    describe("Scenario: a 429 with the seconds in the header only", () => {
        it("the error carries the seconds", async () => {
            failWith(429, {}, { "Retry-After": "25" });
            expect((await ask()).error?.retryAfterSeconds).to.equal(25);
        });
    });

    describe("Scenario: a 502 with a category", () => {
        it("the error carries the category", async () => {
            failWith(502, { category: "Blocked" });
            expect((await ask()).error?.category).to.equal("Blocked");
        });
    });
});
