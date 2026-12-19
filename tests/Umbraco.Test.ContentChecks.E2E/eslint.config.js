import clientConfig from "../../src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/eslint.config.js";

// The same rules as the client, from the root install (the E2E project adds no linting packages of its own).
export default [...clientConfig, { ignores: ["playwright/**", "test-results/**"] }];
