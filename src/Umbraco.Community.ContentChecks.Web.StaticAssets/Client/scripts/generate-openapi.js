import { execFileSync } from "node:child_process";
import { readFileSync, writeFileSync } from "node:fs";
import chalk from "chalk";
import { createClient, defaultPlugins } from "@hey-api/openapi-ts";
import { getPort } from "worktree-dev-port";

// Default to this worktree's demo site (port from Umbraco.Community.WorktreeDevPort; start the
// site first). Pass a URL to use another site.
let swaggerUrl = process.argv[2];
if (swaggerUrl === undefined) {
    try {
        swaggerUrl = `https://localhost:${getPort()}/umbraco/openapi/content-checks-management.json`;
    } catch {
        console.error(chalk.red("ERROR: This worktree has no demo site port yet. Start the demo site first, or pass the OpenAPI spec URL."));
        process.exit(1);
    }
}

// types.gen.ts names the server the spec came from in its ClientOptions, which would differ from
// the committed file with each worktree's port. The generator has no option to leave it out, so the
// line is put back as committed. A file git doesn't know yet keeps what was generated.
function keepCommittedBaseUrl() {
    const file = "src/api/types.gen.ts";
    const baseUrlLine = /^\s*baseUrl: .*$/m;
    try {
        const committed = execFileSync("git", ["show", `HEAD:./${file}`], { encoding: "utf8", stdio: ["ignore", "pipe", "ignore"] });
        const line = committed.match(baseUrlLine)?.[0];
        if (line) writeFileSync(file, readFileSync(file, "utf8").replace(baseUrlLine, () => line));
    } catch {
        // Not committed yet: nothing to restore.
    }
}

// Local dev server uses a self-signed certificate.
process.env.NODE_TLS_REJECT_UNAUTHORIZED = "0";

fetch(swaggerUrl)
    .then(async (response) => {
        if (!response.ok) {
            console.error(chalk.red(`ERROR: Failed to fetch OpenAPI spec from ${swaggerUrl} (${response.status})`));
            process.exit(1);
        }

        await createClient({
            input: swaggerUrl,
            output: "src/api",
            plugins: [
                ...defaultPlugins,
                // No baseUrl is baked in: it would be whichever site's port the spec came from, and the
                // backoffice sets the real one when it configures the client.
                { name: "@hey-api/client-fetch", baseUrl: false },
                {
                    name: "@hey-api/sdk",
                    asClass: true,
                    classNameBuilder: "{{name}}Service",
                },
            ],
        });

        keepCommittedBaseUrl();
        console.log(chalk.green("Generated OpenAPI client in src/api"));
    })
    .catch((error) => {
        console.error(chalk.red(`ERROR: ${error.message}`));
        process.exit(1);
    });
