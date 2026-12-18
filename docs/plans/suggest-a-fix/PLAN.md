# Plan: Suggest a fix

**22 tasks in 5 areas.** Core and AI build first, then the endpoints, then the Checks tab.
Tasks in the same parallel group share no files. Specs from `bdd-specs` are listed under each
task's acceptance; they start pending.

Before T21: the demo site needs an Umbraco.AI chat provider and profile with a working key,
so the smoke test can make real AI calls. Without one, T21's smoke test stops at Apply.

## Core

- [ ] **T1** - story: SF2 (AC8). Add an internal `IsTrial` flag to `ContentCheckRunRequest`
  (`Core/Checks/ContentCheckRunRequest.cs`). `ContentCheckRunner` skips
  `ContentCheckReportCompletedNotification` when it's set. Follows the
  suggestions-not-fixes decision in `.claude/memory/`.
  Acceptance: SF2 AC8 spec green; existing runner tests still green.
  depends-on: none. parallel-group: A

- [ ] **T2** - story: SF2 (AC1, AC2, AC3, AC6, AC7). Add `ContentCheckValueOverride`
  (`Core/Suggestions/`: top-level alias, culture, segment, value) and an internal overload of
  `ContentCheckResolutionService.ResolveAsync` that takes it. The root snapshot and every
  cascaded block snapshot read the override in place of the saved value, and report
  `ContentStamp = null` so the result cache is skipped. No storage call anywhere on this
  path.
  Acceptance: SF2 AC1, AC2, AC3, AC6, AC7 specs green (integration, SQLite).
  depends-on: none. parallel-group: A

- [ ] **T3** - story: SF1 (AC5), SF2 (AC4). Add `ContentCheckFieldLocator`
  (`Core/Suggestions/`): from a page, a path of `{propertyAlias, elementKey}` and a top-level
  value, it returns the field's value, culture and segment, editor alias, data type key, and
  the `maxLength` from `IPropertyEditorSchemaService` (Textbox and Textarea). It returns a
  "not found" result for a path that isn't in the value, and "unsupported" for editors other
  than `Umbraco.TextBox`, `Umbraco.TextArea` and `Umbraco.RichText`. Reads blocks with the
  existing element sources.
  Acceptance: SF1 AC5 and SF2 AC4 specs green; locator specs for not found and unsupported
  green.
  depends-on: none. parallel-group: A

- [ ] **T4** - story: SF3. Add the internal seam and models in `Core/Suggestions/`:
  `IContentCheckSuggestionWriter` (`IsAvailableAsync`, `WriteAsync`, `PlaceAsync`),
  `ContentCheckSuggestionWriteRequest` (field, value now, problems in order, limits, page
  context, earlier suggestions), `ContentCheckSuggestionWriteResult` (value, or declined with a
  reason, or a failure with a category), `ContentCheckSuggestionOutcome` (status, value,
  basedOn, displayValue, fixed, stillOpen, notReChecked, reason) and
  `IContentCheckSuggestionService`.
  Acceptance: builds; `dotnet format --verify-no-changes` clean.
  depends-on: none. parallel-group: A

- [ ] **T5** - story: SF1 (AC1 to AC8). `ContentCheckSuggestionService` finds a field's open
  problems: stored results when the sent value equals the saved one (no checks run),
  otherwise the field's checks run on the override (T2) with `IsTrial` (T1). Only results whose
  targets, or criteria targets, name the field, culture and segment count. Ordered Mandatory,
  Recommended, Optional. None gives `NothingToFix` with no writer call.
  Acceptance: SF1 AC1 to AC8 specs green.
  depends-on: T1, T2, T3, T4

- [ ] **T6** - story: SF2 (AC4, AC5, AC9), SF3 (AC1 to AC9). The service's write and re-check
  loop: call the writer, place the value with `PlaceAsync`, re-check the field's Free checks
  plus the failing Metered ones on the new top-level value, apply `maxLength` and the
  "drops a rich text block" rule, list page-HTML problems as `notReChecked`. `Suggested` needs
  one fix and nothing newly failing; otherwise one more try with what's still open; then
  `NoPassingValue`. At most 2 writer calls.
  Acceptance: SF2 AC4, AC5, AC9 and SF3 AC1 to AC9 specs green.
  depends-on: T5

- [ ] **T7** - **wire: suggestion service into the Core composer.** story: SF3 (AC1).
  Register `IContentCheckSuggestionService`, `ContentCheckFieldLocator` and the resolution
  overload's dependencies in `Configuration/ContentChecksBuilderExtensions.cs`. No writer is
  registered by Core.
  Acceptance: an integration test resolves `IContentCheckSuggestionService` from the booted
  test site, with a fake writer, and gets `Suggested` for a real saved page.
  depends-on: T6

## AI

- [ ] **T8** - story: SF4 (AC1, AC2, AC9, AC10). Add `ContentChecksSuggestionOptions`
  (`AI/Suggestions/`, section `ContentChecks:Suggestions`, `Profile`). `IsAvailableAsync`
  resolves the profile: the alias when set (must exist and be a Chat profile, else a warning
  naming it and off), else Umbraco.AI's default Chat profile through `IAIProfileService`.
  Acceptance: SF4 AC1, AC2, AC9, AC10 specs green.
  depends-on: T4. parallel-group: B

- [ ] **T9** - story: SF4 (AC6), SF3 (AC5, AC6). Add `SuggestionPromptBuilder` and
  `SuggestionReply` (`{ value, declined, reason }`). The system message says: fix the listed
  problems in order, keep to the limits, never invent names, numbers, dates, prices or quotes
  (decline and say what's missing instead), don't repeat the earlier values, and for rich text
  keep links, images and blocks. The user message carries page name, field name, current
  value, problems, limits and other text fields, cut to 4,000 characters of page text.
  Acceptance: SF4 AC6 spec green; prompt specs for problems, earlier values and the
  no-invent rule green.
  depends-on: T4. parallel-group: B

- [ ] **T10** - story: SF4 (AC3, AC4, AC5, AC7, AC11). `AIContentCheckSuggestionWriter.WriteAsync`
  with `IAIChatService.GetChatResponseAsync` and `AIChatBuilder`: `WithAlias("content-check-suggest-fix")`,
  `WithProfile` when set, `WithOutputSchema(AIOutputSchema.FromType<SuggestionReply>())`,
  `TryGetResult<T>`. Rich text goes through `RichTextSimplifiedPropertyValueTransformer`'s
  `TransformToWriteValueAsync`. `AIProviderException` keeps its category,
  `AIGuardrailBlockedException` becomes `Blocked`, a `ContentFilter` finish reason or
  unreadable reply becomes `Unknown`.
  Acceptance: SF4 AC3, AC4, AC5, AC7, AC11 specs green.
  depends-on: T8, T9, T11 (T11 creates the writer class)

- [ ] **T11** - story: SF4 (AC8). `AIContentCheckSuggestionWriter.PlaceAsync` with
  `IAIPropertyValueDispatcher` (`SetValue`, path of `ForProperty`/`ForBlock` segments, the
  page's content type and variants as `AIDocumentMetadata`).
  Acceptance: SF4 AC8 spec green against a real two-level Block List value.
  depends-on: T4. parallel-group: B

- [ ] **T12** - **wire: AI suggestion writer into the AI composer.** story: SF4 (AC1, AC2).
  Register the writer and bind the options in `Configuration/ContentChecksAIBuilderExtensions.cs`.
  Add a `ContentChecks:Suggestions` example to the demo site's settings (no key in it).
  Acceptance: on the running demo site, `IContentCheckSuggestionWriter` resolves to the AI
  writer and `IsAvailableAsync` is true with the demo's default chat profile.
  depends-on: T7, T10, T11

## Management API

- [ ] **T13** - story: SF5 (AC6). Add `ContentCheckSuggestionRateLimiter`
  (`Web/Suggestions/`): 10 requests a minute per user key, sliding window, in memory, gives the
  seconds until the next free slot.
  Acceptance: SF5 AC6 limiter spec green.
  depends-on: none. parallel-group: A

- [ ] **T14** - story: SF5 (AC1 to AC9). Add `SuggestFixController` and its models
  (`Web/Api/Management/Suggestion/`), on the plain `ContentChecksApiControllerBase` with
  `ContentChecksRunAccess.CanStartAsync` in the action (authorize first, then 404). Maps
  outcomes to 200, locator results to 400 and 404, no writer or profile to 409, the limiter to
  429 with `Retry-After`, failures to 502 with the category. Cancels the work after 60
  seconds as `Transient`. Logs `Authentication` and `Unknown` with details. No
  `ProducesResponseType(403)` (see the OpenAPI 403 gotcha).
  Acceptance: SF5 AC1 to AC9 specs green (`ManagementApiTest`).
  depends-on: T7, T13

- [ ] **T15** - story: SF6 (AC1 to AC6). Add `CanSuggest` and `Segment` to `CheckSummaryPlace`
  and `CheckSummaryPlaceResponseModel`. `ContentCheckSummaryBuilder` sets `CanSuggest` from
  an optional `IContentCheckSuggestionWriter` (`IsAvailableAsync`, once per summary), the
  place's editor alias, and "names one field".
  Acceptance: SF6 AC1 to AC6 specs green.
  depends-on: T4. parallel-group: B

- [ ] **T16** - **wire: suggestion endpoint and summary fields into the Management API.**
  story: SF5 (AC1), SF6 (AC1). Start the demo site, run `npm run generate-client`, commit the
  regenerated `api/` client.
  Acceptance: on the running demo site, a real `POST suggestion` for Home's Search
  description returns 200 or a provider 502 (not 404 or 500); `GET check-summary` for Home
  shows `canSuggest` true on that place; the OpenAPI document loads.
  depends-on: T12, T14, T15

## Backoffice

- [ ] **T17** - story: SF7 (AC1, AC2, AC3). Keep `culture`, `segment` and `canSuggest` on
  `CheckSummaryPlace` in `document-checks-summary.types.ts` and its data source mapper. Add
  the Suggest a fix button to `checks-row.element.ts`: on a one-place row, and on each place
  of an expanded merged row, only when `canSuggest`. Localize every string under
  `contentChecks_suggest*` in `localization/en.ts`.
  Acceptance: SF7 AC1 to AC3 component specs green.
  depends-on: T16

- [ ] **T18** - story: SF8 (AC10). Add `@umbraco-ai/core` as a dev dependency of the client for
  types, matched to the Umbraco.AI version the AI project targets, and mark it external in
  the Vite build next to `@umbraco-cms/backoffice`. Follow `umbraco-dependencies`.
  Acceptance: `npm run build` passes; the built bundle has no static import of
  `@umbraco-ai/core`.
  depends-on: none. parallel-group: B

- [ ] **T19** - story: SF8 (AC1 to AC15). Add `suggest-fix.modal-token.ts`,
  `suggest-fix-modal.element.ts` and `suggestion.repository.ts` under
  `document-checks/suggestions/`, register the modal in `document-checks/manifests.ts`, and
  open it with `umbOpenModal` from the button. The modal sends the request on open with the
  fresh top-level value, shows the states in the states mockup, builds the heading from the
  row's `where` and the place's block names, marks "Current (not saved yet)" by comparing
  that one value, renders rich text through `sanitizeHTML`, dynamically imports
  `@umbraco-ai/core` for `uai-disclosure-notice`, and aborts the request on Close.
  Acceptance: SF8 AC1 to AC15 component specs green; matches `mockups/checks-suggest-modal.png`
  and `mockups/checks-suggest-states.png`.
  depends-on: T17, T18

- [ ] **T20** - story: SF9 (AC1 to AC10). Add `apply-suggestion.ts`: read the top-level value
  fresh, compare the field with `basedOn` and confirm with `umbConfirmModal` when it changed,
  place the value through `PropertyValueOperationsService`, stage it with
  `UaiDocumentAdapter.applyValueChange`, and show the adapter's refusal in the modal. Keep
  the applied state and the pre-Apply value per place on the Checks workspace context; the row
  shows the Applied line and Undo; Undo writes the old value back the same way; the state
  clears on save, on leaving the page and on a new run.
  Acceptance: SF9 AC1 to AC10 specs green; matches `mockups/checks-suggest.png` and
  `mockups/checks-suggest-confirm.png`.
  depends-on: T19

- [ ] **T21** - **wire: Suggest a fix end to end on the demo site.** story: SF7 (AC1), SF8
  (AC4), SF9 (AC1, AC2, AC4). Playwright test in `tests/Umbraco.Test.ContentChecks.E2E`:
  on Home, ask for a suggestion for Search description and for an FAQ answer two blocks deep,
  apply both, and see them on the Content tab without saving.
  Acceptance: the E2E test passes against the running demo site with a real chat profile;
  smoke screenshots match the three mockups.
  depends-on: T20

## Docs

- [ ] **T22** - story: SF2 (AC6, AC8). Reword `docs/core-contract-spec.md` where it says fixes
  were "cut entirely" (§1 item 1, the `Message` comment, the cut-items row): checks still never
  fix; suggestions are written outside the check and applied only to the open page. Mark
  "Suggest a fix" as built in `docs/ootb-check-suite.md`. Add the audit log note (Umbraco.AI
  keeps prompts, page text included, for 14 days by default) to the feature's PR
  description.
  Acceptance: no doc says fixes are cut without saying where suggestions fit.
  depends-on: T21
