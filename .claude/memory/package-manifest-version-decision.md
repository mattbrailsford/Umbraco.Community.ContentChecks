---
name: package-manifest-version-decision
description: The built umbraco-package.json "version" is stamped from Nerdbank's package version at build, for browser cache busting
type: decision
---

The StaticAssets project's `StampPackageVersion` MSBuild target writes `$(NuGetPackageVersion)`
(from Nerdbank.GitVersioning) into `wwwroot/umbraco-package.json`'s `"version"` on every build.

**Why:** Umbraco appends the manifest version to entry point URLs as the browser cache key.
Code-split chunks are hash-named and don't get it, so a fixed version let browsers keep an old
entry file that imports chunk hashes a newer build no longer ships.
**How to apply:** don't hand-set or pin the version in `Client/public/umbraco-package.json`, and
keep the target if the build or manifest moves.
