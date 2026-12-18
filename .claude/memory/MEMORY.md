# Memory index

One line per file in this folder, newest relevant first. See `README.md` for the format.
- [suggestions-not-fixes-decision](suggestions-not-fixes-decision.md) — checks stay read-only; suggestions go into the open page only; trial re-checks have no cache, storage or notification
- [topics-and-criteria-decision](topics-and-criteria-decision.md) — standard checks are topics plus discovered criteria; dotted criteria config keys; [Range] enforced on save
- [markup-attribution-decision](markup-attribution-decision.md) — rendered findings traced to fields; template findings dropped; own-host absolute URLs matched
- [check-permissions-decision](check-permissions-decision.md) — start a check needs Update on the page, view needs Browse; several-page runs also need section access
- [results-per-culture-decision](results-per-culture-decision.md) — variant pages evaluated and stored per culture; reads narrowed by property variance
- [agent-tool-cultures-decision](agent-tool-cultures-decision.md) — run_content_checks: all cultures when none given, otherCulturesWithMustFix when one is
- [content-stamp-rule-version-decision](content-stamp-rule-version-decision.md) — "v2:" stamp prefix makes old results stale; bump it instead of migrating
- [package-manifest-version-decision](package-manifest-version-decision.md) — umbraco-package.json version stamped from Nerdbank at build, for cache busting
- [openapi-duplicate-403-gotcha](openapi-duplicate-403-gotcha.md) — don't declare ProducesResponseType 403 on authorized actions; it 500s the OpenAPI document
- [workspace-context-ctor-gotcha](workspace-context-ctor-gotcha.md) — Umbraco builds workspace contexts with extra ctor args; use protected factory seams for test fakes, not ctor params
