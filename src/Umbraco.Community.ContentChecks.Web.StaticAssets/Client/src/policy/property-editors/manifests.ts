import type { ManifestPropertyEditorUi } from "@umbraco-cms/backoffice/property-editor";

export const policyPropertyEditorManifests: Array<ManifestPropertyEditorUi> = [
    {
        type: "propertyEditorUi",
        alias: "ContentChecks.PropertyEditorUi.Checks",
        name: "Content Checks Checks Property Editor UI",
        element: () => import("./checks/property-editor-ui-checks.element.js"),
        meta: {
            label: "Checks",
            icon: "icon-circle-dotted-active",
            group: "Common",
        },
    },
];
