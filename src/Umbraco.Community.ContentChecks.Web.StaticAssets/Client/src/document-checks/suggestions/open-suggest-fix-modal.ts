import type { UmbControllerHost } from "@umbraco-cms/backoffice/controller-api";
import { umbOpenModal } from "@umbraco-cms/backoffice/modal";
import type { CcSuggestFixRequest } from "../components/checks-row.element.js";
import { suggestFixModalData } from "./suggest-fix-modal-data.js";
import {
    CC_SUGGEST_FIX_MODAL,
    type CcSuggestFixModalData,
    type CcSuggestFixModalValue,
} from "./suggest-fix.modal-token.js";

/**
 * Opens the Suggest a fix modal for the place a row's Suggest button asked for. Resolves with what
 * the editor chose to apply, or with nothing when they closed the modal.
 */
export async function openSuggestFixModal(
    host: UmbControllerHost,
    { item, place }: CcSuggestFixRequest,
    level?: CcSuggestFixModalData["level"],
): Promise<CcSuggestFixModalValue | undefined> {
    try {
        return await umbOpenModal(host, CC_SUGGEST_FIX_MODAL, { data: { ...suggestFixModalData(item, place), level } });
    } catch {
        // Closing the modal rejects it: nothing was chosen.
        return undefined;
    }
}
