import { esbuildPlugin } from "@web/dev-server-esbuild";
import { playwrightLauncher } from "@web/test-runner-playwright";

export default {
    files: ["./src/**/*.test.ts"],
    nodeResolve: true,

    // Served from the repo root so the pages can load UUI's light theme the way the backoffice does:
    // without its custom properties (--uui-type-small-size and so on) a size test would measure nothing.
    rootDir: "../../..",
    testRunnerHtml: (testFramework) => `<!DOCTYPE html>
        <html>
            <head>
                <link rel="stylesheet" href="/node_modules/@umbraco-ui/uui/dist/themes/light.css" />
            </head>
            <body>
                <script type="module" src="${testFramework}"></script>
            </body>
        </html>`,
    browsers: [playwrightLauncher({ product: "chromium" })],
    plugins: [esbuildPlugin({ ts: true, tsconfig: "./tsconfig.json", target: "auto" })],
};
