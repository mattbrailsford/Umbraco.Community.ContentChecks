import { umbExtensionsRegistry } from "@umbraco-cms/backoffice/extension-registry";
import { umbLocalizationRegistry } from "@umbraco-cms/backoffice/localization";
import { localizationManifests } from "../localization/manifests.js";

/** Registers the package's translations and loads English, so `localize.term` renders text, not keys. */
export async function loadTranslations() {
    // A test file may load them from several describes: register each manifest once.
    umbExtensionsRegistry.registerMany(
        localizationManifests.filter((m) => !umbExtensionsRegistry.isRegistered(m.alias)),
    );
    await umbLocalizationRegistry.loadLanguage("en");
}
