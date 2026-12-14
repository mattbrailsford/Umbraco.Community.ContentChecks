import type { ManifestModal } from "@umbraco-cms/backoffice/modal";

export const policyCheckModalManifests: Array<ManifestModal> = [
    {
        type: "modal",
        alias: "ContentChecks.Modal.CheckTypePicker",
        name: "Content Checks Check Type Picker Modal",
        element: () => import("./check-type-picker/check-type-picker-modal.element.js"),
    },
    {
        type: "modal",
        alias: "ContentChecks.Modal.CheckConfigEditor",
        name: "Content Checks Check Config Editor Modal",
        element: () => import("./check-config-editor/check-config-editor-modal.element.js"),
    },
];
