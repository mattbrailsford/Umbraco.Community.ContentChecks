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
                "@hey-api/client-fetch",
                {
                    name: "@hey-api/sdk",
                    asClass: true,
                    classNameBuilder: "{{name}}Service",
                },
            ],
        });

        console.log(chalk.green("Generated OpenAPI client in src/api"));
    })
    .catch((error) => {
        console.error(chalk.red(`ERROR: ${error.message}`));
        process.exit(1);
    });
