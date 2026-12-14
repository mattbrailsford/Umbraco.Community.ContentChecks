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
