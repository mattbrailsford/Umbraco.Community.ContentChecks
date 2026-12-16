# Plan: Out-of-the-box checks, Wave 1

**25 tasks in 6 areas.** Build starts only after `checks-results-redesign` merges to `v18/dev` (DECISION-LOG): T18 and T22 change files that branch adds.

Pending specs: 105 unit and 3 integration specs (one test class per story, under `tests/`), plus 5 frontend specs in `model-editor.element.test.ts` and `checks-details.element.test.ts`. Not specs, checked by smoke test or measurement instead: S13 AC3 and AC4 (T23), S14 AC2 and AC3 (T24). The specs are uncommitted on `v18/dev` and move to the feature branch when the build starts.

Parallel groups: **A** (T1, T5, T7, T8, T20, T23) needs nothing. **B** (T10 to T15) is the six topics, once the framework (T3, T4, T9) is in.

## Core

- [x] **T1** - story: S1 (AC4, AC5). Result model. Add `ContentCheckCriterionResult` (alias, name, status, message, instruction, fixer, targets) and `ContentCheckFixer` (`Editor`, `Template`, `Both`) in `Checks/`. Add optional `Criteria` to `ContentCheckResult`, and optional `Path` (`ContentCheckLocationStep[]`) and `Element` (locator, snippet) to `ContentCheckTarget`. Shapes: SPEC "Endpoints". No migration: the result JSON column already holds the whole result.
  Acceptance: S1 AC4 and AC5 specs green; a stored result with criteria round-trips through the SQLite integration repository unchanged.
  depends-on: none. parallel-group: A

- [x] **T2** - story: S1 (framework). Criterion contract in `Criteria/`: internal `IContentCheckCriterion` (alias, name, topic alias, group, fixer, default status, default on, config type), `[ContentCheckCriterion(topicAlias, alias, name, Group = …)]`, `ContentCheckCriterionBase<TItem, TConfig>`, `ContentCheckCriterionContext` (culture, segment, phrase lists, content key), and `ContentCheckCriterionCollection` + builder following `ContentCheckCollectionBuilder`. Register built-in criteria explicitly in `AddContentChecks` as well (ARCHITECTURE guess 4).
  Acceptance: a unit test resolves a fake criterion from the collection by topic alias.
  depends-on: T1

- [x] **T3** - story: S1 (AC1, AC2, AC3, AC6, AC7, AC8, AC9). `Topics/TopicContentCheckBase.cs`: collect items once, run each switched-on criterion for the topic, drop results whose fixer resolves to `Template` and log them in one `Information` entry per item per run (R4, R5), set `status` to the worst remaining (R1), `NotApplicable` when nothing ran or nothing applied. Works for both property and markup topics (two thin bases over it, matching `PropertyContentCheckBase` and `MarkupContentCheckBase`).
  Acceptance: S1 specs green using a fake topic and fake criteria.
  depends-on: T2

- [x] **T4** - story: S2 (AC1, AC2, AC3, AC4, AC6, AC7, AC8, AC9). `Topics/TopicConfigSchema.cs`: extend `ContentCheckConfigSchemaBuilder` so a topic's schema is its own fields, then for each criterion an "On" toggle (label = criterion name, description = its one line, default = criterion default) followed by its config fields, keyed by dotted path `criteria.<criterionAlias>.enabled` and `criteria.<criterionAlias>.<field>` (R6). The builder makes these keys from the criterion alias and the camelCase property name; it refuses, at startup, a criterion alias containing a dot. The key alone decides nesting: the value at the end of a path is stored whole, whatever its type. Criteria with no group get group `criteria`; named groups map to `#ccFieldGroups_<group>Label` as fields do today. Field order puts the `criteria` group first, then named groups in the order their first criterion is listed. `ContentCheckConfigResolver` binds each `criteria.<alias>` block straight to the criterion's typed config, filling missing blocks and fields from defaults.
  Acceptance: S2 AC1, AC2, AC3, AC4, AC6, AC7, AC8 and AC9 specs green against the schema and resolver.
  depends-on: T2

- [x] **T5** - story: S3 (all). `PhraseLists/`: `IContentCheckPhraseLists.Get(listName, culture)`, embedded `Resources/en.json` and `da.json` (contents: SPEC "Phrase lists"), `ContentCheckPhraseListOptions` bound to `ContentChecks:PhraseLists:Path` (default `config/content-checks`, relative to the content root). Files are read once at startup (guess 5); lookup order R14 using `ILanguageService` and `FallbackIsoCode`; a malformed site file logs a `Warning` and is skipped (R15). Matching is case-insensitive and trimmed.
  Acceptance: S3 specs green, with site files in a temp folder.
  depends-on: none. parallel-group: A

- [x] **T6** - story: S5 (AC2, AC3, AC4, AC5). Add property listing to `IContentCheckSnapshot` (alias, editor alias, culture, segment, raw value) and implement it in `ContentCheckSnapshot`, `InMemoryContentCheckSnapshot` and `ContentCheckElementInstanceSnapshot`. `Fields/ContentCheckFieldReader.cs` walks the item's properties and, on the root only, every nested block through `ContentCheckElementSourceCollection`, giving each value its `ContentCheckLocationStep` path (R12, R13).
  Acceptance: S5 AC2 to AC5 specs green.
  depends-on: T1

- [x] **T7** - story: S4 (AC5), S10 (framework). `Fields/ContentCheckLinkValueParser.cs`: turn Content Picker, Multinode Treepicker, Multi URL Picker, Media Picker and Rich Text values into link references (document or media key, or external URL), including Rich Text `{localLink:…}` and `data-udi` images. Other editors return nothing (SPEC guess 4).
  Acceptance: unit specs for each editor's stored value shape, taken from the spike's demo values.
  depends-on: none. parallel-group: A

- [x] **T8** - story: S4 (AC1, AC2, AC3), S14 (AC1). `Markup/ContentCheckPageModel.cs`: from the parsed document, find the content area (R7), apply exclusions (R8), and list every image, link and heading with its document position and an element locator and snippet. Built lazily once per run on `ContentCheckMarkupContext`, so four markup topics share one fetch, one parse and one model.
  Acceptance: S4 AC1 to AC3 and S14 AC1 specs green.
  depends-on: none. parallel-group: A

- [x] **T9** - story: S4 (AC4 to AC13). `Markup/ContentCheckAttributionIndex.cs` and matching in the page model: build field occurrences from T6 and T7 (media URLs via `IPublishedUrlProvider.GetMediaUrl`, document URLs for the run's culture, headings from Rich Text, Text String and the node name), normalise per R10a, then match in the order of ARCHITECTURE "Attribution" (content area first, each occurrence used once, leftover outside, no-content-area rule). Unmatched content-area findings are capped at `Warn` with "This comes from another page." (R10). One `Information` log entry when no content area is found.
  Acceptance: S4 AC4 to AC13 specs green, using page fixtures saved from the spike's demo pages.
  depends-on: T3, T6, T7, T8

## Topics

- [x] **T10** - story: S6 (all). `Topics/Images/`: `ImagesCheck` (alias `images`, Metered, markup), `ImageItem`, and the seven criteria in SPEC's Images table, with groups per SPEC "Check settings modal" (`altTextQuality`) and R16.
  Acceptance: S6 specs green.
  depends-on: T3, T4, T5, T9. parallel-group: B

- [x] **T11** - story: S7 (all). `Topics/Headings/`: `HeadingsCheck` (alias `headings`), `HeadingItem`, five criteria per SPEC's Headings table. `one-h1` is page-wide; `no-skipped-levels` reads the content area only.
  Acceptance: S7 specs green.
  depends-on: T3, T4, T9. parallel-group: B

- [x] **T12** - story: S8 (all). `Topics/Links/`: `LinksCheck` (alias `links`), `LinkItem`, seven criteria per SPEC's Links table, group `linkText`, R17. `new-window-announced` is off by default.
  Acceptance: S8 specs green.
  depends-on: T3, T4, T5, T9. parallel-group: B

- [ ] **T13** - story: S9 (all). `Topics/SearchAppearance/`: `SearchAppearanceCheck` (alias `search-appearance`), `PageHeadItem` from `<head>` only, eight criteria per SPEC's table, groups `title` and `description`, R18 wording. No field attribution: findings take the criterion's fixer (SPEC guess 3).
  Acceptance: S9 specs green.
  depends-on: T3, T4, T5, T8. parallel-group: B

- [ ] **T14** - story: S10 (all). `Topics/LinkTargets/`: `LinkTargetsCheck` (alias `link-targets`, Free, property), `LinkTargetItem` from T6 and T7, three criteria per SPEC's table. Existence, trash and published state come from `IDocumentService`/`IMediaService` lookups batched per run; scheduled publish counts as published.
  Acceptance: S10 specs green; an integration test covers a deleted and a trashed target on SQLite.
  depends-on: T3, T4, T6, T7. parallel-group: B

- [ ] **T15** - story: S11 (all). `Topics/PlaceholderText/`: `PlaceholderTextCheck` (alias `placeholder-text`, Free, property), `TextItem` from Text String, Textarea and Rich Text values (Rich Text as text), one criterion `no-placeholder`, whole-word matching except `[insert`.
  Acceptance: S11 specs green.
  depends-on: T3, T4, T5, T6. parallel-group: B

- [ ] **T16** - story: S13 (AC2, AC5). Delete `Markup/Checks/ImageAltTextCheck.cs`, `Markup/Checks/H1HeadingCheck.cs` and their unit tests. A stored policy check with `image-alt-text` is skipped, as `ContentCheckResolutionService` already does for unknown aliases.
  Acceptance: S13 AC5 spec green; the solution builds with no references to the old types.
  depends-on: T10, T11

- [ ] **T17** - **wire: topics, criteria and phrase lists into `AddContentChecks`.** story: S13 (AC1), S3 (AC6). Register the six topics, every built-in criterion, the phrase list service and its options in `Configuration/ContentChecksBuilderExtensions.cs`.
  Acceptance: on the running demo site, the check type list endpoint returns the six topics and not the two deleted checks; the Images schema endpoint returns the grouped fields from T4.
  depends-on: T5, T10, T11, T12, T13, T14, T15, T16

## Server

- [ ] **T18** - story: S12 (AC1, AC2, AC3, AC6). In the redesign's `Summary/ContentCheckSummaryBuilder.cs`: a result with `criteria` makes one row per criterion result that isn't `Pass` or `NotApplicable`, keyed `<checkKey>:<criterionAlias>`, its instruction from the criterion result, one place per target, carrying `path` and the element locator. Results without `criteria` keep the redesign's behaviour.
  Acceptance: S12 AC1, AC2, AC3 and AC6 specs green.
  depends-on: T1

- [ ] **T19** - **wire: criterion results into the Management API.** story: S12 (AC1). Regenerate the client (`npm run generate-client` against the running demo site) so `criteria`, `path` and `element` appear in the results and summary models.
  Acceptance: a real request to the results endpoint for demo Home returns an Images result with a `criteria` list; the regenerated client compiles.
  depends-on: T17, T18

## Backoffice

- [ ] **T20** - story: S2 (AC3, AC4). Add the package's `en` localization (manifest + file) if `checks-results-redesign` hasn't, with `ccFieldGroups_criteriaLabel` "Criteria", `ccFieldGroups_altTextQualityLabel` "Alt text quality", `ccFieldGroups_linkTextLabel` "Link text", `ccFieldGroups_titleLabel` "Page title" and `ccFieldGroups_descriptionLabel` "Meta description". There is no localization file today.
  Acceptance: the keys resolve in the backoffice (checked in T21).
  depends-on: none. parallel-group: A

- [ ] **T21** - **wire: grouped criteria into the check settings modal.** story: S2 (AC1, AC3, AC4, AC5). Confirm `cc-model-editor` renders the T4 schema as the mockup: General, then "Criteria", then named groups; each criterion toggle with no text beside it. Changes to `core/components/model-editor/model-editor.element.ts`:
  1. Read each field's value by dotted path (`criteria.alt-length.min`) instead of `model[field.key]`; a key with no dots behaves as today.
  2. Build the emitted model as nested objects from the dotted keys, in both `#populatePropertyValues` and `#onChange`.
  3. Replace the shallow `#isModelEqual` with a deep compare, or nested models never match and the form re-initialises on every echo.
  4. Give `umb-property` a dot-free alias (for example `criteria__alt-length__min`) and map it back, unless the build shows the property dataset accepts dots.
  5. Localize group headings with `this.localize.string(groupKey)`. Today the raw `#ccFieldGroups_…` key would show; no check uses groups yet, so nobody has seen it.
  No change for group order (the server sends fields in order and the form keeps first-seen order) or the toggle text (Umbraco's toggle editor shows no text by default).
  Acceptance: smoke test on the demo site's "Configure Images" modal matches `mockups/check-settings.png`, and saving Length minimum 20 stores `criteria.alt-length.min` = 20 in the policy.
  depends-on: T17, T20

- [ ] **T22** - story: S12 (AC4, AC5, AC7). In the redesign's `document-checks/components/checks-details.element.ts`: one row per non-passing criterion result ("Images › Not placeholder text", its place and message), and one rolled-up row per topic, "All N other criteria passed" (or "All N criteria passed"). Non-topic checks keep one row.
  Acceptance: component tests for the three cases green; smoke test on demo Home matches `mockups/show-details.png`.
  depends-on: T19

## Demo site

- [ ] **T23** - story: S13 (AC3, AC4). `scripts/install-demo-site.sh` and `install-demo-site.ps1`: after the Clean starter kit installs, wrap the layout's page body in `<main>` and add the missing `faqRow` block view, from files in `scripts/templates/`.
  Acceptance: a fresh demo install renders Home with a `<main>` and a 200 response.
  depends-on: none. parallel-group: A

## Shipping

- [ ] **T24** - story: S14 (AC2, AC3). Measure on the demo Home page: each markup topic's time after the fetch, and a full run of all six topics. Record the figures in `BUILD-LOG.md`; if over target, profile the page model and attribution before anything else.
  Acceptance: under 50 ms per markup topic and under 2 s for all six, on a dev machine.
  depends-on: T19, T23

- [ ] **T25** - **wire: Wave 1 end to end on the demo site.** story: S4 (AC9, AC10, AC11), S12 (AC1, AC4). Add a policy with all six topics to the demo's Home document type, introduce one problem per topic in a draft, and run the checks from the Checks view.
  Acceptance: each problem shows as its own row with the right field and block; the nav and footer links do not show; Show details matches the mockup.
  depends-on: T21, T22, T23
