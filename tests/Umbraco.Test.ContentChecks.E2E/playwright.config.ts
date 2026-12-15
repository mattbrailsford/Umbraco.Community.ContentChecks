import { defineConfig, devices } from "@playwright/test";
import { getPort } from "worktree-dev-port";
import "dotenv/config";

// Each worktree tests its own demo site. Umbraco's helpers read URL, not Playwright's baseURL,
// so both are set to the same address. Set URL yourself to test another site.
if (!process.env.URL) {
    let port: number;
    try {
        port = getPort();
    } catch {
        throw new Error("This worktree has no demo site port yet. Run the demo site once, or set URL.");
    }
    process.env.URL = `https://localhost:${port}`;
}

export const STORAGE_STATE = process.env.STORAGE_STATE_PATH ?? "playwright/.auth/user.json";
process.env.STORAGE_STATE_PATH = STORAGE_STATE;

export default defineConfig({
    testDir: "./tests",
    // One site and one SQLite database shared by every test, so run them one at a time.
    workers: 1,
    // Generous because the first requests to a cold-started site are slow; a warm site answers fast.
    expect: { timeout: 15_000 },
    use: {
        baseURL: process.env.URL,
        ignoreHTTPSErrors: true,
        testIdAttribute: "data-mark",
    },
    webServer: {
        command: "dotnet run --project ../../demos/v18/Umbraco.Community.ContentChecks.DemoSite",
        url: `${process.env.URL}/umbraco`,
        ignoreHTTPSErrors: true,
        reuseExistingServer: true,
        timeout: 180_000,
    },
    projects: [
        // A cold-started site can take well over the default 30 s to answer the first login.
        { name: "setup", testMatch: "**/*.setup.ts", timeout: 180_000 },
        {
            name: "e2e",
            testMatch: "**/*.spec.ts",
            dependencies: ["setup"],
            use: { ...devices["Desktop Chrome"], storageState: STORAGE_STATE },
        },
    ],
});
