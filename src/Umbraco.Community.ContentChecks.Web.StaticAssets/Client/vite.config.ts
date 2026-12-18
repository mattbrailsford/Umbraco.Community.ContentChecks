import { defineConfig } from "vite";
import { resolve } from "path";

export default defineConfig({
    build: {
        lib: {
            entry: {
                "content-checks-manifests": resolve(__dirname, "src/manifests.ts"),
                "content-checks-app": resolve(__dirname, "src/app.ts"),
            },
            formats: ["es"],
        },
        outDir: "../wwwroot",
        emptyOutDir: true,
        sourcemap: true,
        rollupOptions: {
            // /^@umbraco/ also covers @umbraco-ai/core: Umbraco.AI is optional, so it is
            // never bundled and only types come from it.
            external: [/^@umbraco/],
        },
    },
});
