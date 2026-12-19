import { ApiHelpers } from "@umbraco-cms/acceptance-test-helpers";
import { expect, test } from "../support/checks-content";
import { blockKeyContaining, CHECKS_TAB, CONTENT_TAB, runChecks, suggestAndApply } from "../support/suggest-fix";

const FAQ_QUESTION = "Is Umbraco open source?";

// Runs against the demo site's own Home page, not a spec-built document: the suggestions need its
// real fields (Meta description, the FAQ block in Content Rows) and an Umbraco.AI chat profile
// with a working key. Nothing is saved, so Home is left as it was.
// The FAQ question must be answerable from general knowledge: the AI declines to invent facts.
// A demo site seeded before that question changed is patched to it on the next startup.

// Two real AI calls, each up to 90 seconds.
test.describe.configure({ timeout: 240_000 });

test("suggests and applies a Meta description and a two-level FAQ answer on Home, without saving", async ({ page }) => {
    const api = new ApiHelpers(page);
    const home = await api.document.getByName("Home");
    const savedBefore = await api.document.get(home.id);

    const faqBlockKey = blockKeyContaining(savedBefore, "contentRows", FAQ_QUESTION);

    await page.goto(`/umbraco/section/content/workspace/document/edit/${home.id}`);
    await page.getByTestId(CHECKS_TAB).click();
    await runChecks(page);

    const view = page.locator("cc-document-checks-workspace-view");
    const rows = view.locator("cc-checks-row");
    const headline = view.locator("cc-checks-status-card .headline");
    const pending = view.locator("cc-checks-status-card [data-mark='applied-pending']");
    const failureCount = await headline.innerText();
    const metaDescription = await suggestAndApply(page, rows.filter({ hasText: "Add a meta description" }));

    // The fix is pending, not fixed: the failure count describes the saved page, so it stays, with a note beside it.
    await expect(pending).toHaveText("1 applied, save to keep");
    await expect(headline).toContainText(failureCount);

    // The unanswered FAQ items are grouped into one row; open it to reach the item (a place sits inside the group row).
    await view.getByRole("button", { name: /Add an answer to \d+ FAQ items/ }).click();
    const faqAnswer = await suggestAndApply(page, rows.getByTestId("check-place").filter({ hasText: FAQ_QUESTION }));

    await expect(pending).toHaveText("2 applied, save to keep");

    // The applied values show in their editors on the Content tab.
    await page.getByTestId(CONTENT_TAB).click();
    await page.getByRole("tab", { name: "SEO", exact: true }).click();
    await expect(
        page.locator("umb-property").filter({ hasText: "Meta description" }).locator("textarea, input").first(),
    ).toHaveValue(metaDescription);
    await page.getByRole("tab", { name: "Content", exact: true }).last().click();
    // Open the FAQ block by its edit link, not its label: labels fill in lazily, and every FAQ shows
    // "[No heading]" until its own label is ready.
    await page.locator(`a[href*="/block/edit/${faqBlockKey}/view/content"]`).first().click();
    await page.getByRole("link", { name: FAQ_QUESTION }).click();
    await expect(page.locator("umb-property").filter({ hasText: "Answer" }).locator("textarea").last()).toHaveValue(
        faqAnswer,
    );

    // Apply stages the values in the open page only: the saved document is unchanged.
    expect(await api.document.get(home.id)).toEqual(savedBefore);
});
