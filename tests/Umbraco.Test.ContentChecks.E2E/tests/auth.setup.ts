import { expect, test as setup } from "@playwright/test";
import { UiHelpers } from "@umbraco-cms/acceptance-test-helpers";
import { STORAGE_STATE } from "../playwright.config";

// A cold-started site compiles and boots on its first requests, which can take well over the
// default 30 s, so the whole login gets more room.
const COLD_START_MS = 180_000;

setup("authenticate", async ({ page, request }) => {
    // Warm up: poll until the backoffice answers, so the login below starts against a ready site.
    await expect
        .poll(
            async () =>
                (
                    await request.get("/umbraco", { ignoreHTTPSErrors: true, timeout: 15_000 }).catch(() => null)
                )?.status(),
            {
                message: "The backoffice should answer",
                timeout: COLD_START_MS / 2,
                intervals: [1_000, 2_000, 5_000],
            },
        )
        .toBeLessThan(500);

    const umbracoUi = new UiHelpers(page);
    await umbracoUi.goToBackOffice();
    await umbracoUi.login.enterEmail(process.env.UMBRACO_USER_LOGIN!);
    await umbracoUi.login.enterPassword(process.env.UMBRACO_USER_PASSWORD!);
    await umbracoUi.login.clickLoginButtonAndWaitForBackOffice();
    await page.context().storageState({ path: STORAGE_STATE });
});
