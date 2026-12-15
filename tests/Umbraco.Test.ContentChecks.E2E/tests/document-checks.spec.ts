import { expect, test } from "@playwright/test";
import { UiHelpers } from "@umbraco-cms/acceptance-test-helpers";

test("opens the Checks view on a document", async ({ page }) => {
    const umbracoUi = new UiHelpers(page);
    await umbracoUi.goToBackOffice();
    await umbracoUi.content.goToSection("Content");

    // Open the first document in the content tree.
    await page.locator("umb-document-tree-item").first().getByRole("link").first().click();

    const checksTab = page.getByTestId("workspace:view-link:ContentChecks.WorkspaceView.DocumentChecks");
    await expect(checksTab).toBeVisible();
    await checksTab.click();

    await expect(page).toHaveURL(/\/content-checks$/);
    await expect(page.locator("cc-document-checks-workspace-view")).toBeVisible();
});

const CHECKS_TAB = "workspace:view-link:ContentChecks.WorkspaceView.DocumentChecks";
const SUMMARY_URL = "/content-checks/management/api/v1/check-summary/";

test("shows the failure count on the Checks tab badge after a run, red when something must be fixed", async ({
    page,
}) => {
    const umbracoUi = new UiHelpers(page);
    await umbracoUi.goToBackOffice();
    await umbracoUi.content.goToSection("Content");

    // Home, which the demo seed gives a failing Mandatory and a failing Recommended check.
    await page.locator("umb-document-tree-item").first().getByRole("link").first().click();

    const checksTab = page.getByTestId(CHECKS_TAB);
    await checksTab.click();

    // Start a run, so the result doesn't depend on what an earlier run left stored. The badge
    // reads the summary again when the run ends.
    const summaryResponse = page.waitForResponse((r) => r.url().includes(SUMMARY_URL));
    await page.locator("cc-document-checks-workspace-view").getByRole("button", { name: /Run|Check again/ }).click();
    const summaryAfterRun = await summaryResponse;
    expect(summaryAfterRun.status()).toBe(200);

    // The redesigned list: a card that says how many things to fix, then the Must fix panel.
    const view = page.locator("cc-document-checks-workspace-view");
    await expect(view.locator("cc-checks-status-card")).toContainText(/Fix \d+ things? before you publish/);
    await expect(view.locator("cc-checks-panel").first()).toContainText("Must fix");

    // The badge isn't drawn on the active tab, so go back to the Content tab.
    await page.getByTestId("workspace:view-link:Umb.WorkspaceView.Document.Edit").click();

    const badge = checksTab.locator("umb-badge");
    const summary = await summaryAfterRun.json();
    await expect(badge).toHaveText(String(summary.mustFix.length + summary.suggestions.length));
    // Umbraco only sets `attention` on the red "invalid" badge colour.
    await expect(badge).toHaveAttribute("attention", "");
});

test("an admin opens the details table from Show details on the Checks tab", async ({ page }) => {
    const umbracoUi = new UiHelpers(page);
    await umbracoUi.goToBackOffice();
    await umbracoUi.content.goToSection("Content");
    await page.locator("umb-document-tree-item").first().getByRole("link").first().click();
    await page.getByTestId(CHECKS_TAB).click();

    const view = page.locator("cc-document-checks-workspace-view");
    const foot = view.locator("cc-checks-foot");
    await expect(foot.getByRole("button", { name: "Show details" })).toBeVisible();
    await expect(view.locator("cc-checks-details")).toHaveCount(0);

    await foot.getByRole("button", { name: "Show details" }).click();

    const details = view.locator("cc-checks-details");
    // Passed rows are folded: if every check passed there is only the toggle, so open it first.
    const toggle = details.locator("button.toggle");
    await expect(details.locator("uui-table").or(toggle).first()).toBeVisible();
    if ((await details.locator("uui-table").count()) === 0) await toggle.click();
    await expect(details.locator("uui-table-head-cell")).toHaveText(["Result", "Level", "Check", "Where"]);
    await expect(details.locator("uui-table-row").first()).toBeVisible();
    await expect(details.locator("uui-box")).toHaveCount(0);
});

test("lists the to-do rows on the Checks tab, and a row with several places opens in place", async ({ page }) => {
    const umbracoUi = new UiHelpers(page);
    await umbracoUi.goToBackOffice();
    await umbracoUi.content.goToSection("Content");
    await page.locator("umb-document-tree-item").first().getByRole("link").first().click();
    await page.getByTestId(CHECKS_TAB).click();

    const view = page.locator("cc-document-checks-workspace-view");
    const rows = view.locator("cc-checks-row");
    await expect(rows.first()).toBeVisible();
    await expect(rows.first().locator(".instruction")).not.toBeEmpty();

    // A row with 2+ places is a button that opens in place to list them.
    const toggle = rows.locator(".summary.expandable").first();
    await expect(toggle).toHaveAttribute("aria-expanded", "false");
    await toggle.click();
    await expect(toggle).toHaveAttribute("aria-expanded", "true");
    await toggle.click();
    await expect(toggle).toHaveAttribute("aria-expanded", "false");
});
