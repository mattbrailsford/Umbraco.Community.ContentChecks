import { ApiHelpers } from "@umbraco-cms/acceptance-test-helpers";
import { expect, test } from "../support/checks-content";
import { blockKeyContaining, CHECKS_TAB, CONTENT_TAB, runChecks, suggestAndApply } from "../support/suggest-fix";

const PAGE_NAME = "Multilingual FAQ";
const DANISH_QUESTION = "Er Umbraco open source?";
const DANISH = "da";
const ENGLISH = "en-US";

// Runs against the demo site's seeded "Multilingual FAQ" page (ContentChecksMultilingualSeed.cs): a
// culture-variant page whose FAQ block has a heading and an empty answer in each language. It opens
// the page in Danish, applies a suggestion to the block's Danish answer, and checks that English was
// left alone. Needs an Umbraco.AI chat profile with a working key. Nothing is saved.

test.describe.configure({ timeout: 150_000 });

test("applies a suggestion to a block's Danish answer only, without saving", async ({ page }) => {
    const api = new ApiHelpers(page);
    const faqPage = await api.document.getByName(PAGE_NAME);
    const savedBefore = await api.document.get(faqPage.id);
    const blockKey = blockKeyContaining(savedBefore, "faqBlocks", DANISH_QUESTION);
    const editUrl = `/umbraco/section/content/workspace/document/edit/${faqPage.id}`;

    // Open in the non-default language and check it.
    await page.goto(`${editUrl}/${DANISH}`);
    await page.getByTestId(CHECKS_TAB).click();
    await runChecks(page);

    // One row, with one place, and its own Suggest button.
    const view = page.locator("cc-document-checks-workspace-view");
    const row = view.locator("cc-checks-row").filter({ hasText: /answer/i });
    const danishAnswer = await suggestAndApply(page, row);

    // The block's answer in the open page, in the language shown now.
    const openBlockAnswer = async () => {
        await page.getByTestId(CONTENT_TAB).click();
        await page.locator(`a[href*="/block/edit/${blockKey}/view/content"]`).first().click();
        return page.locator("umb-property").filter({ hasText: "Answer" }).locator("textarea").last();
    };

    await expect(await openBlockAnswer()).toHaveValue(danishAnswer);

    // Switch language the way the workspace does (a history push, so the unsaved page stays open).
    await page.evaluate((url) => history.pushState(null, "", url), `${editUrl}/${ENGLISH}`);
    await expect(await openBlockAnswer()).toHaveValue("");

    // Apply stages the value in the open page only: the saved document is unchanged.
    expect(await api.document.get(faqPage.id)).toEqual(savedBefore);
});
