import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { CheckTypeResponseModel } from "../../../api/types.gen.js";
import type { ContentChecksPolicyCheckModel } from "../../types.js";

export interface ContentChecksCheckConfigEditorModalData {
    checkType: CheckTypeResponseModel;
    existingCheck?: ContentChecksPolicyCheckModel;
}

export interface ContentChecksCheckConfigEditorModalValue {
    check: ContentChecksPolicyCheckModel;
}

export const CONTENT_CHECKS_CHECK_CONFIG_EDITOR_MODAL = new UmbModalToken<
    ContentChecksCheckConfigEditorModalData,
    ContentChecksCheckConfigEditorModalValue
>("ContentChecks.Modal.CheckConfigEditor", {
    modal: {
        type: "sidebar",
        size: "medium",
    },
});
