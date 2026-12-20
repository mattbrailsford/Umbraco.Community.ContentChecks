import type { Locator, Page } from "@playwright/test";
import { expect } from "@playwright/test";

export const CHECKS_TAB = "workspace:view-link:ContentChecks.WorkspaceView.DocumentChecks";
export const CONTENT_TAB = "workspace:view-link:Umb.WorkspaceView.Document.Edit";
export const SUMMARY_URL = "/content-checks/management/api/v1/check-summary/";
export const SUGGESTION_URL = "/content-checks/management/api/v1/suggestion";

/** Clicks "Check now" (or "Check again") and waits for the check summary. */
export async function runChecks(page: Page) {
    const summaryResponse = page.waitForResponse((r) => r.url().includes(SUMMARY_URL));
    await page
        .locator("cc-document-checks-workspace-view")
        .getByRole("button", { name: /Check now|Check again/ })
        .click();
    expect((await summaryResponse).status()).toBe(200);
}

/** The key of the top-level block in the property that holds the text somewhere inside it. */
export function blockKeyContaining(
    document: { values: { alias: string; value: unknown }[] },
    propertyAlias: string,
    text: string,
): string {
    const rows = document.values.find((v) => v.alias === propertyAlias)?.value as {
        contentData: { key: string }[];
    };
    const block = rows.contentData.find((entry) => JSON.stringify(entry).includes(text));
    if (!block) throw new Error(`No "${propertyAlias}" block holds "${text}".`);
    return block.key;
}

/** Asks for a suggestion on a row, applies it, and returns the suggested text. */
export async function suggestAndApply(page: Page, row: Locator): Promise<string> {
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
