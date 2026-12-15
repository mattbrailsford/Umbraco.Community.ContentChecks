/**
 * Bundle Entry Point
 * This file is the entry point for Umbraco's bundle loader.
 * It ONLY exports the manifests array - nothing else.
 * Umbraco's bundle loader iterates over ALL exports looking for manifest-like
 * structures (objects with a `type` property). Exporting anything else (class
 * instances, context tokens, singletons) will cause errors.
 */
import type { UmbExtensionManifestKind } from "@umbraco-cms/backoffice/extension-registry";
import { sectionManifests } from "./section/manifests.js";
import { policyManifests } from "./policy/manifests.js";
import { documentChecksManifests } from "./document-checks/manifests.js";
import { guardManifests } from "./guard/manifests.js";
import { localizationManifests } from "./localization/manifests.js";

export const manifests: Array<UmbExtensionManifest | UmbExtensionManifestKind> = [
    ...sectionManifests,
    ...policyManifests,
    ...documentChecksManifests,
    ...guardManifests,
    ...localizationManifests,
];
