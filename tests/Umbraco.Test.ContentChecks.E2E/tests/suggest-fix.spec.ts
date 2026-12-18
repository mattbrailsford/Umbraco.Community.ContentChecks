import type { Locator, Page } from "@playwright/test";
import { ApiHelpers } from "@umbraco-cms/acceptance-test-helpers";
import { expect, test } from "../support/checks-content";

const CHECKS_TAB = "workspace:view-link:ContentChecks.WorkspaceView.DocumentChecks";
const CONTENT_TAB = "workspace:view-link:Umb.WorkspaceView.Document.Edit";
const SUMMARY_URL = "/content-checks/management/api/v1/check-summary/";
const SUGGESTION_URL = "/content-checks/management/api/v1/suggestion";

// Runs against the demo site's own Home page, not a spec-built document: the suggestions need its
// real fields (Search description, the FAQ block in Content Rows) and an Umbraco.AI chat profile
// with a working key. Nothing is saved, so Home is left as it was.

async function runChecks(page: Page) {
    const summaryResponse = page.waitForResponse((r) => r.url().includes(SUMMARY_URL));
    await page
        .locator("cc-document-checks-workspace-view")
        .getByRole("button", { name: /Check now|Check again/ })
        .click();
    expect((await summaryResponse).status()).toBe(200);
}

// Asks for a suggestion on a row, applies it, and returns the suggested text.
async function suggestAndApply(page: Page, row: Locator): Promise<string> {
    const suggestionResponse = page.waitForResponse((r) => r.url().includes(SUGGESTION_URL), { timeout: 90_000 });
    await row.getByRole("button", { name: "Suggest a fix" }).click();

    const response = await suggestionResponse;
    expect(response.status()).toBe(200);
    const outcome = await response.json();
    expect(outcome.status).toBe("Suggested");

    const modal = page.locator("cc-suggest-fix-modal");
    await modal.getByRole("button", { name: "Apply" }).click();
    await expect(modal).toHaveCount(0);
    await expect(row).toContainText("Applied. Save the page to keep it.");
    return outcome.displayValue as string;
}

test.skip("suggests and applies a Search description and a two-level FAQ answer on Home, without saving", async ({
    page,
}) => {
    const api = new ApiHelpers(page);
    const home = await api.document.getByName("Home");
    const savedBefore = await api.document.get(home.id);

    await page.goto(`/umbraco/section/content/workspace/document/edit/${home.id}`);
    await page.getByTestId(CHECKS_TAB).click();
    await runChecks(page);

    const rows = page.locator("cc-document-checks-workspace-view").locator("cc-checks-row");
    const searchDescription = await suggestAndApply(page, rows.filter({ hasText: "Search description" }));
    const faqAnswer = await suggestAndApply(page, rows.filter({ hasText: "Can I cancel any time?" }));

    // The applied values show in their editors on the Content tab.
    await page.getByTestId(CONTENT_TAB).click();
    await expect(
        page.locator("umb-property").filter({ hasText: "Search description" }).locator("textarea, input"),
    ).toHaveValue(searchDescription);
    await page.getByText("FAQ: Pricing questions").click();
    await page.getByText("Can I cancel any time?").click();
    await expect(page.locator("umb-property").filter({ hasText: "Answer" }).last()).toContainText(faqAnswer);

    // Apply stages the values in the open page only: the saved document is unchanged.
    expect(await api.document.get(home.id)).toEqual(savedBefore);
});
