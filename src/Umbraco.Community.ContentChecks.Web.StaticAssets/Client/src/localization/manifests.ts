export const localizationManifests: Array<UmbExtensionManifest> = [
    {
        type: "localization",
        alias: "ContentChecks.Localization.En",
        name: "Content Checks English",
        weight: 100,
        meta: { culture: "en" },
        js: () => import("./en.js"),
    },
];
