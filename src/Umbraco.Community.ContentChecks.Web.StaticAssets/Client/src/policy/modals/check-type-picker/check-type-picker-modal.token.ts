import { UmbModalToken } from "@umbraco-cms/backoffice/modal";
import type { CheckTypeResponseModel } from "../../../api/types.gen.js";
import type { ContentChecksPolicyCheckModel } from "../../types.js";

export interface ContentChecksCheckTypePickerModalData {
    checkTypes: CheckTypeResponseModel[];
    headline?: string;
}

export interface ContentChecksCheckTypePickerModalValue {
    checkType: CheckTypeResponseModel;
    check: ContentChecksPolicyCheckModel;
}

export const CONTENT_CHECKS_CHECK_TYPE_PICKER_MODAL = new UmbModalToken<
    ContentChecksCheckTypePickerModalData,
    ContentChecksCheckTypePickerModalValue
>("ContentChecks.Modal.CheckTypePicker", {
    modal: {
        type: "sidebar",
        size: "small",
    },
});
