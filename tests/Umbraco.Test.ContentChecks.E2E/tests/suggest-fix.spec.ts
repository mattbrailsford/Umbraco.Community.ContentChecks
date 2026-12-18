import type { Locator, Page } from "@playwright/test";
import { ApiHelpers } from "@umbraco-cms/acceptance-test-helpers";
import { expect, test } from "../support/checks-content";

const CHECKS_TAB = "workspace:view-link:ContentChecks.WorkspaceView.DocumentChecks";
const CONTENT_TAB = "workspace:view-link:Umb.WorkspaceView.Document.Edit";
const SUMMARY_URL = "/content-checks/management/api/v1/check-summary/";
const FAQ_QUESTION = "Is Umbraco open source?";
const SUGGESTION_URL = "/content-checks/management/api/v1/suggestion";

// Runs against the demo site's own Home page, not a spec-built document: the suggestions need its
// real fields (Meta description, the FAQ block in Content Rows) and an Umbraco.AI chat profile
// with a working key. Nothing is saved, so Home is left as it was.
// The FAQ question must be answerable from general knowledge: the AI declines to invent facts.
// A demo site seeded before that question changed still has the old one: reinstall the demo site
// or edit the unanswered item in the second FAQ to "Is Umbraco open source?".

async function runChecks(page: Page) {
    const summaryResponse = page.waitForResponse((r) => r.url().includes(SUMMARY_URL));
    await page
        .locator("cc-document-checks-workspace-view")
        .getByRole("button", { name: /Check now|Check again/ })
        .click();
    expect((await summaryResponse).status()).toBe(200);
}

// The key of the top-level Content Rows block that holds the text somewhere inside it.
function blockKeyContaining(document: { values: { alias: string; value: unknown }[] }, text: string): string {
    const rows = document.values.find((v) => v.alias === "contentRows")?.value as {
        contentData: { key: string }[];
    };
    const block = rows.contentData.find((entry) => JSON.stringify(entry).includes(text));
    if (!block) throw new Error(`No Content Rows block holds "${text}".`);
    return block.key;
}

// Asks for a suggestion on a row, applies it, and returns the suggested text.
async function suggestAndApply(page: Page, row: Locator): Promise<string> {
    const suggestionResponse = page.waitForResponse((r) => r.url().includes(SUGGESTION_URL), { timeout: 90_000 });
    await row.getByRole("button", { name: "Suggest a fix" }).click();

    const response = await suggestionResponse;
    expect(response.status()).toBe(200);
    const outcome = await response.json();
    expect(outcome.status, JSON.stringify(outcome)).toBe("Suggested");

    // The modal shows the response: the suggested value, and the Checked lines.
    const modal = page.locator("cc-suggest-fix-modal");
    await expect(modal).toContainText(outcome.displayValue);
    for (const text of [...outcome.fixed, ...outcome.stillOpen, ...outcome.notReChecked] as string[]) {
        await expect(modal).toContainText(text);
    }

    await modal.getByRole("button", { name: "Apply" }).click();
    await expect(modal).toHaveCount(0);
    await expect(row).toContainText("Applied. Save the page to keep it.");
    return outcome.displayValue as string;
}

// Two real AI calls, each up to 90 seconds.
test.describe.configure({ timeout: 240_000 });

test("suggests and applies a Meta description and a two-level FAQ answer on Home, without saving", async ({ page }) => {
    const api = new ApiHelpers(page);
    const home = await api.document.getByName("Home");
    const savedBefore = await api.document.get(home.id);

    const faqBlockKey = blockKeyContaining(savedBefore, FAQ_QUESTION);

    await page.goto(`/umbraco/section/content/workspace/document/edit/${home.id}`);
    await page.getByTestId(CHECKS_TAB).click();
    await runChecks(page);

    const view = page.locator("cc-document-checks-workspace-view");
    const rows = view.locator("cc-checks-row");
    const metaDescription = await suggestAndApply(page, rows.filter({ hasText: "Add a meta description" }));

    // The unanswered FAQ items are grouped into one row; open it to reach the item (a place sits inside the group row).
    await view.getByRole("button", { name: /Add an answer to \d+ FAQ items/ }).click();
    const faqAnswer = await suggestAndApply(page, rows.locator(".place").filter({ hasText: FAQ_QUESTION }));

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
