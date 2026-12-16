# Plan: Checks results redesign

**18 tasks in 5 areas.** Core and the server summary come first, then the API and its permissions, then the backoffice. The first tasks that can run side by side are T1 (browser test setup) and T2 (the `Instruction` field).

> [!IMPORTANT]
> **1 guess needs your OK.**
>
> 1. T1 finishes the Playwright setup (browser tests on Umbraco's helpers) so the backoffice stories get executable specs, per STORIES guess 1. The project is in place; it has no test yet.\
>    *If not:* T1 goes, and T13 to T17 are accepted by a smoke test on the demo site instead.

## Setup

- [x] **T1** - story: VIEW-1 to VIEW-5 (all). The Playwright project exists in `tests/Umbraco.Test.ContentChecks.E2E` (config, `@umbraco-cms/acceptance-test-helpers`, login in `tests/auth.setup.ts`). Still missing: one passing test that opens a document's Checks tab on the demo site (a `*.spec.ts` on the `e2e` project).
  Acceptance: `npx playwright test` passes the one test against the running demo site.
  depends-on: none. parallel-group: A

## Core

- [x] **T2** - story: CORE-1 (AC5, AC6, AC7). Add `Instruction` (`string?`) to `ContentCheckResult` in `src/Umbraco.Community.ContentChecks.Core/Checks/ContentCheckResult.cs`, documented as the plain-words line for whoever fixes it (editors today), with `Message` kept as the technical line. Stored as part of the result JSON, no migration (ARCHITECTURE Decisions).
  Acceptance: CORE-1 AC5 to AC7 specs go green; a stored result without the field deserializes with `Instruction` null.
  depends-on: none. parallel-group: A

- [x] **T3** - story: CORE-1 (AC1, AC2, AC3). Fill `Instruction` on failure in `Checks/Examples/RequiredPropertyCheck.cs`, `Markup/Checks/ImageAltTextCheck.cs` and `Markup/Checks/H1HeadingCheck.cs`, in the wording CORE-1's AC give.
  Acceptance: CORE-1 AC1 to AC3 specs go green.
  depends-on: T2. parallel-group: B

- [x] **T4** - story: CORE-1 (AC4). Add optional `Guidance` (string?, init, generic "reference text the editor can open, such as the rubric the content was judged against") to `ContentCheckResult`. In `src/Umbraco.Community.ContentChecks.AI/Checks/RubricContentCheck.cs` add an optional config field "Instruction for editors" (declared like the other config fields). On fail, `Instruction` is that field when set, else "Rewrite this to meet the rubric below."; `Guidance` is the rubric text. The Decision API (Umbraco.AI.Core 18.9) returns only a probability, so there is no model advice. Pass results carry neither.
  Acceptance: CORE-1 AC4, AC8 and AC9 specs go green.
  depends-on: T2. parallel-group: B

## Server: the summary

- [x] **T5** - story: SUM-1 (all), SUM-2 (all). Add internal `IContentCheckSummaryBuilder` and `ContentCheckSummaryBuilder` in `src/Umbraco.Community.ContentChecks.Web/Summary/`: state (R1), dropped results (R2), Must fix and Suggestions by live level (R3, SPEC guess 1), Warn as a suggestion on any level, `passedCount`, `notEvaluatedCount` (SPEC guess 6), `blocksPublish` (SPEC R11: couldn't be checked, fail closed, and the Guard resolves Block for the current user at the check's level; reuse `IGuardResolutionService` or the gate service), `totalCount`, `checkedAtUtc` and `isStale` (R9, SPEC guess 4). Rows are unmerged for now, one per result. Specs in `tests/Umbraco.Test.ContentChecks.Unit/Summary/` (`CheckSummaryStateTests.cs` for SUM-1, `CheckSummaryListsTests.cs` for SUM-2), activated from pending.
  Acceptance: SUM-1 and SUM-2 specs go green.
  depends-on: T2

- [x] **T6** - story: SUM-3 (all). Add plain-words fields to the builder: `instruction` with fallback (R5, SPEC guess 5) and `guidance` (R12; a merged row keeps it only when every place shares it), read from one internal finding per result (one per result today), `where` from tab, property and element type names via `IContentTypeService` (R6), `fallbackLabel` (R7), `labelTemplate`, `isWholePage` and empty `places` for untargeted results.
  Acceptance: SUM-3 specs go green (`CheckSummaryPlainWordsTests.cs`, activated from pending).
  depends-on: T5

- [x] **T7** - story: SUM-4 (all). Merge rows by `key` at 2+ places in both lists (R4, SPEC guess 2), `where` as the shared path, per-place `advice`, and page order for rows and places with whole-page rows last (R8, SPEC guess 3). Places are never deduped by field path; two places in one field stay two.
  Acceptance: SUM-4 specs go green (`CheckSummaryMergeAndOrderTests.cs`, activated from pending).
  depends-on: T6

## Management API

- [x] **T8** - story: SUM-1 (AC1 to AC3), SUM-5 (AC6). Add `GET /check-summary/{contentKey}?culture=&segment=` in `Api/Management/CheckSummary/`: `CheckSummaryControllerBase`, `ByContentKeyCheckSummaryController`, `CheckSummaryResponseModel` (with `blocksPublish`), `CheckSummaryItemResponseModel` (with `key` and `guidance`), `CheckSummaryPlaceResponseModel` (shapes in SPEC), route and group in `Constants.cs`. For now it uses the existing section-access policy; T9 changes that. Returns 404 for an unknown document.
  Acceptance: SUM-5 AC6 spec goes green; an integration test on `UmbracoTestServerTestBase` gets 200 with the SPEC shape for a checked document.
  depends-on: T7

- [x] **T9** - story: SUM-5 (AC1, AC4, AC7). Add a document Browse requirement and handler in `Authorization/`, and put the summary endpoint on it instead of section access (ARCHITECTURE guess 1, R10). Everything else stays on section access.
  Acceptance: SUM-5 AC1, AC4 and AC7 specs go green as integration tests with a Browse-only user and a section-only user.
  depends-on: T8

- [x] **T10** - story: SUM-5 (AC2, AC3, AC5). Let `StartEvaluationController` and `ContentCheckRunHub` accept a Browse-only user when the run is for one document they can browse.
  Acceptance: SUM-5 AC2, AC3 and AC5 specs go green as integration tests.
  depends-on: T9

- [x] **T11** - **wire: the summary into the running site.** story: SUM-1 (AC3), SUM-5 (AC1). Register `ContentCheckSummaryBuilder` in the package's Composer, confirm the endpoint is in the `content-checks-management` OpenAPI document, and regenerate the backoffice client (`npm run generate-client`) into `Client/src/api/`.
  Acceptance: on the demo site, a Browse-only editor's `GET /umbraco/content-checks/management/api/v1/check-summary/{Home key}` returns 200 with the Home page's rows; the generated client has a `getCheckSummaryByContentKey` call.
  depends-on: T10

## Backoffice

- [x] **T12** - story: VIEW-5 (all). Change `document-checks/document-checks-badge.workspace-context.ts` to read counts from the summary: Must fix rows plus Suggestion rows, red if any Must fix, else orange, hidden at 0.
  Acceptance: VIEW-5 specs go green.
  depends-on: T11. parallel-group: C

- [x] **T13** - story: VIEW-1 (all). Rewrite `document-checks/document-checks-workspace-view.element.ts` to load the summary and draw the Checked state, with new `components/checks-status-card.element.ts`, `checks-panel.element.ts`, `checks-row.element.ts` (text and where, no buttons) and `block-label.element.ts` (`umb-ufm-render` with the fallback, ARCHITECTURE guess 2). Plain strings, since the package has no localization file. Matches `mockups/checks-view.html`.
  Acceptance: VIEW-1 specs go green.
  depends-on: T11. parallel-group: C

- [x] **T14** - story: VIEW-2 (all). Make `checks-row.element.ts` expand in place when it has 2+ places: "N places" toggle, whole row clickable, Enter and Space, places with name and advice, open state kept across reloads by row `key`. A row with `guidance` also has a collapsed "What's checked" toggle that shows the text inline (not a popup), keyboard-operable (Enter and Space).
  Acceptance: VIEW-2 specs go green.
  depends-on: T13. parallel-group: D

- [x] **T15** - story: VIEW-3 (all). Add the other states to the workspace view: Never checked, Checking (run hub progress, last results kept), Changed since, Unsaved changes note, All passed and No checks as a plain card, Couldn't load, and run failure (today's toast, card back to its last state). Matches `mockups/checks-states.html`.
  Acceptance: VIEW-3 specs go green.
  depends-on: T13. parallel-group: D

- [x] **T16** - story: VIEW-4 (all). Add `components/checks-details.element.ts`: the admin table from the existing results endpoint, with no box round it. Show details on the "other checks look good" line, only for users with the Content Checks section; Try again right-aligned on the "couldn't be checked" line, with "Publishing is blocked until this can be checked." when `blocksPublish` is true (VIEW-1 AC9). Matches the built screen (the old mockup is in `mockups/later/`).
  Acceptance: VIEW-4 specs go green.
  depends-on: T15

- [x] **T17** - **wire: the redesigned view into the document workspace.** story: VIEW-1 (AC1), VIEW-5 (AC1). The existing `workspaceView` and `workspaceContext` manifests in `document-checks/manifests.ts` load the new elements; build the client (`npm run build`) so the package's static assets carry them.
  Acceptance: on the demo site, a Browse-only editor opens Home, sees the badge count, opens the Checks tab, and sees the list from `mockups/checks-view.html`, including the expandable FAQ row.
  depends-on: T12, T14, T16

- [x] **T16a** - story: VIEW-3 (Never checked), VIEW-4 (couldn't be checked). Three empty-state fixes, added after T17 from the demo:
  1. A new, unsaved document shows "Save this page to check it" (not "We couldn't load the checks"), with no button.
  2. "Save this page" and "Never checked" each show a ghost preview below the card: faded Must fix (2 rows) and Suggestions (1 row) groups, `aria-hidden`, not clickable. Never checked keeps its "Check now" button. Matches `mockups/checks-empty-states.html` (except that mockup's "Check this page" label: keep "Check now").
  3. Checks skipped because a blocking check failed are no longer counted under "couldn't be checked". They show as "N more checks will run once the must-fix items are fixed", with no Try again button. Genuinely not-evaluated checks keep the "couldn't be checked" line and Try again. If the summary can't tell the two apart, add a separate count to the summary response (additive, regenerate the client).
  Acceptance: component tests cover each state; on the demo site a new unsaved page shows the save state with the ghost preview, and Home's skipped checks show the "will run once" line.
  depends-on: T16, T17

- [x] **T16b** - story: VIEW-4 (couldn't be checked, AC9). Fix the skipped line from T16a. Skipped checks are the metered (AI) checks, skipped at any level when a mandatory free check fails, so some can be must-fix.
  1. Add an additive `skippedMandatoryCount` to the summary (builder, response model, mapping, regenerated client).
  2. The skipped line names them when there are any: "2 more checks, 1 of them must-fix, will run once the must-fix items are fixed." (one check: "1 more must-fix check will run once ..."). Unchanged wording when none are mandatory.
  3. When `blocksPublish` is true and the cause is a skipped check, the skipped line ends with "Publishing is blocked until these can be checked." The "couldn't be checked" line keeps its own note only when it is the cause. Split `blocksPublish` by cause on the server if needed (additive), so the note sits on the right line and never on a line that isn't shown.
  Acceptance: unit tests for the new count and the cause split; component tests for each wording and note placement; on the demo site, a FailClosed mandatory AI check skipped on Home shows the must-fix count and the blocked note.
  depends-on: T16a

- [x] **T16c** - story: VIEW-2 (row names). Block fields show their editor-facing name, not the alias: a required field inside a block reads "Add Page title", not "Add pageTitle". `ContentCheckElementInstanceSnapshot` implements `GetPropertyName` from the element type (looked up by its alias or key, cached so it isn't fetched per block; cache cleared when content types change). Built in `ContentCheckResolutionService` (around line 133).
  Acceptance: unit test for the block snapshot's names; on the demo site Home's block rows show the field names.
  depends-on: T16b

- [x] **T16d** - story: VIEW-2 (row text), user feedback on the demo. Make row text read like `mockups/checks-view.html`, and keep every text size at 12px or more.
  1. One place inside a block with a label: "Add an answer to "Can I cancel any time?"" (field name, then the block's label in quotes).
  2. Several places of one block type: "Add an icon to 2 cards" (count plus the element type name, simple English plural). Mixed block types: "Add an answer in 3 places".
  3. On the page itself (no block): "Add a meta description", as now but with the article.
  4. "a" or "an" picked from the next word's first sound (vowel letter rule is enough).
  5. A block with no usable label never shows "Image:" or "[No heading]". Use the element type name ("Image block") instead, in the row text, the breadcrumb and the expanded places.
  6. No text in the document Checks view, its badge or its details table renders below 12px (check the computed font size, not only the CSS).
  7. The document Checks view uses the full width of the workspace: no max-width on the card, panels or foot (user, after T16d started).
  8. The "No checks for this page" state showed the same ghost preview as "Save this page" and "Never checked" (T16a), below its card (user, after T16d started). Superseded: it now shows the card alone, no ghost rows.
  Check-specific wording like the mockup's "Add who said the quote ..." is out of scope (a check-type change for later).
  Acceptance: unit or component tests for each wording rule; a component test or smoke that finds no text under 12px; on the demo site Home's rows read as above.
  depends-on: T16c

- [x] **T16e** - story: VIEW-4 (details table), user feedback on the demo. Put the weight of `components/checks-details.element.ts` on failures:
  1. Sort Fail, then Warn, then couldn't be checked (NotEvaluated, skipped included), then Pass. Within each, Mandatory, Recommended, Optional, then page order.
  2. Result moves to the first column.
  3. The check's configured name ("FAQ answer required") is the main line; the check type ("Required property") is the small secondary line.
  4. Passed rows are folded behind a "Show N passed checks" toggle (keyboard-operable, Enter and Space).
  5. Level gets its own narrow column right after Result, so it never moves: Mandatory a solid tag, Recommended an outlined tag, Optional plain grey text (user, replacing the tag in the check cell after seeing it).
  Text stays at 12px or more (T16d). Where stays the raw path (an admin view).
  Acceptance: component tests for order, columns, the fold and the tag; on the demo site Home's details show failures first and passes folded.
  depends-on: T16d

- [x] **T16f** - story: VIEW-4 (details table), user feedback on the demo. Make the Result pills in `components/checks-details.element.ts` as bold as the Mandatory level tag: solid (the UUI tag's primary look), keeping their colours (Pass positive, Fail danger, Warn warning, couldn't be checked default).
  Acceptance: component test for each result's look; on the demo site Home's details show solid result pills.
  depends-on: T16e

- [x] **T16g** - story: VIEW-4 (details table), user feedback on the demo. In `components/checks-details.element.ts`:
  1. "Not checked" result pill: solid grey (it now looks like the solid navy Mandatory tag).
  2. Level tags use the UUI tag's secondary look, coloured by level: Mandatory red, Recommended orange, Optional blue. Optional becomes a tag too (was plain grey text).
  Acceptance: component tests for each look and colour; on the demo site Home's details show the new looks, and Not checked no longer matches any level tag.
  depends-on: T16f

- [x] **T16h** - story: VIEW-4 (details table), user feedback on the demo. The "Not checked" result pill in `components/checks-details.element.ts` becomes an outlined pill with a dotted border and no fill (the solid grey from T16g is too dark).
  Acceptance: component test for the look; on the demo site Home's details show it.
  depends-on: T16g

## Docs

- [x] **T18** - story: SUM-5 (AC1). Add the summary endpoint and the Browse permission change to `docs/management-api-ui-spec.md`.
  Acceptance: the doc names the endpoint, its responses, and who can call it.
  depends-on: T11

## Agent tools

- [x] **T19** - user request after the UI work: help AI agents understand results the way the redesign helps editors, so an agent that changes content checks its work and only publishes when every must-fix check passes and no guard rule would block it. In `src/Umbraco.Community.ContentChecks.AI/Tools/`:
  1. `run_content_checks` entries add, additively: `checkKey`, `checkName`, `instruction`, `guidance` (rubric text), `notEvaluatedReason` (so skipped and broken differ), and a `path` in exactly the shape Umbraco.AI's block-aware edit tools take (`set_umbraco_content_value`, `clear_umbraco_content_value`; Umbraco.AI v18/dev `Tools/Umbraco/ContentPropertyValueOperationHelper.cs`): an array of segments, each `{"alias": ...}` or `{"blockKey": <block content key>}`, starting and ending with an alias, nesting by alternating them, e.g. `[{"alias":"contentRows"},{"blockKey":"<guid>"},{"alias":"answer"}]`. Block Grid area blocks need no area segment; a property on a block's settings uses the settings key. Each entry also carries its own `culture` and `segment`, so an agent passes `contentKey`, `path`, `culture` and `segment` straight to the edit tool. A whole-page result has no path. Keep the editor-facing field and block names alongside as `where` (display only). Match the shape only: no new package reference to Umbraco.AI.Core types beyond what the AI project already has.
  2. The result adds `mustFixCount`, `suggestionCount`, and `publishBlocked` for the calling backoffice user, from the shared publish-gate rule (`ContentCheckLocations` and the guard resolution the gate uses), never a copy. With no user or no guard, it says so rather than guessing.
  3. Both tool descriptions tell the agent the loop: run after every change; to fix an entry, pass its `path`, `culture` and `segment` to `set_umbraco_content_value` (or `clear_umbraco_content_value`); fix must-fix (Mandatory fails) first, then suggestions where sensible; content is ready only when there are no must-fix items and `publishBlocked` is false; never publish while blocked; stop at the round cap and hand the rest to a human.
  4. `list_content_check_policies` adds each check's instruction (if set), so an agent can see what will be asked of it before writing.
  5. Update `docs/ai-integration-spec.md` to match.
  Acceptance: unit tests for the new fields, the block location and `publishBlocked` (blocked, not blocked, no guard), proving it agrees with the publish gate; an integration test calling the tool through the Umbraco.AI tool pipeline if the project has one, else the smoke calls it on the demo site for Home.
  depends-on: T16g

- [x] **T19a** - user request after T19. `run_content_checks` must check that the calling backoffice user may browse the document (Browse permission, start nodes included) before it evaluates anything, the same rule as the summary endpoint (`Authorization/ContentChecksDocumentBrowseHandler.cs`, through `IContentPermissionAuthorizer`). Look at how Umbraco.AI's own content tools authorize (`/Users/matt/Documents/Work/Umbraco/Umbraco.AI`, v18/dev, `Umbraco.AI/src/Umbraco.AI.Core/Tools/Umbraco/UmbracoReadAuthorizer.cs`) and match its behaviour and refusal shape where it fits. Denied or no user: a failed result with a plain message, no evaluation, no round counted, and nothing that confirms the page exists. Also check whether `list_content_check_policies` needs a gate (for example the Content Checks section, as the policy API has) and add it if so.
  Acceptance: unit or integration tests for allowed, denied (no Browse), outside start nodes, and no user; the round counter is unchanged on denial.
  depends-on: T19
- [x] **T19b** - user request after T19a (bug found live). An agent called `run_content_checks` on an invariant page (Home) with `culture: "en-US"` and got 20 must-fix items where the Checks tab shows 6: checks read invariant fields with the culture, get null, and fail filled fields. Read each value with the culture only when that property varies by culture, and with the segment only when it varies by segment; otherwise read it invariant. Apply this in `ContentCheckSnapshot` and in the block snapshot (`ContentCheckElementInstanceSnapshot`, using the element type's property variance), the way Umbraco.AI narrows reads (`AIVariantId.ForVariations`). Check the publish gate gets this right when publishing one culture of a variant page with shared (invariant) fields.
  Acceptance: tests for an invariant page checked with a culture (same result as with none), a variant page (culture field read in that culture, shared field read invariant), and a block on each; the agent tool on Home with `en-US` matches the Checks tab counts.
  depends-on: T19a

## Follow-up sweep (user request after T19b: clear every follow-up in this PR)

Each task: find the cause before changing code; if a fix needs a product choice the plan doesn't make, return a Question.

- [x] **T20** - Saving results on SQLite can fail with "database is locked" (`EFCoreContentCheckResultRepository.ReplaceForContentAsync`; a slow first "Check now" ends on "Not checked yet" with a toast, see DECISION-LOG VIEW-3). Find why two writes clash and fix it so a save waits or retries instead of failing; keep SQL Server unchanged. Also fix the same "database is locked" seen in the integration tests.
  Acceptance: a test that saves results for the same page twice at once passes on SQLite; no "database is locked" in the integration run.
- [x] **T21** - Browse-only users: (a) when the live-update connection drops or is refused, the Checks tab never refreshes; add a polling fallback (or the nearest existing reload path) so results still arrive; (b) they can start metered (AI) checks with no limit. Find what limit or permission applies to other users and apply the same rule; if none exists, return a Question with the options.
  Acceptance: component or e2e test showing results arrive with the live connection off; a test for the AI-run rule.
  depends-on: T20
- [x] **T22** - API and agent-tool correctness: (a) starting a check on an unknown page key returns 201; return 404 with no evaluation, and document the 404 and the existing 403 in the OpenAPI output; (b) `list_content_check_policies` shows null default instructions, so return the real default text each check uses; (c) whole-page results add no place to their row, so give them a clear "Whole page" place in the UI row and the agent `where`; (d) `SharedWhere` depends on item positions, so make it match by key.
  Acceptance: tests for each of (a) to (d).
- [x] **T23** - Variance leftovers after T19b: (a) `ContentCheckResolutionService.cs` (around lines 140-143) reads nested block values from every culture; narrow them the same way as T19b; (b) results stored before T19b keep the same content stamp, so an old wrong Fail can stay; make them re-evaluate (for example by including a rule version in the stamp); (c) add tests for segment narrowing and an integration test through `ContentCheckEvaluationService` on a real invariant document checked with a culture.
  Acceptance: the tests in (c) plus one for each of (a) and (b).
- [x] **T23a** - Bugs found in T22 and T23: (a) the background run stores results with a null culture but they are read by exact culture, so variant pages may never see them; make store and read agree (one culture per stored result, or a clear invariant key) and test it on a variant page; (b) when no culture is given, the fallback takes the first stored culture rather than the default language; use the default language; (c) `list_content_check_policies` still shows null default instructions for every check except the rubric check, because the others word them at run time; give checks a way to state their default instruction (a seam, not a check alias in the tool) so the tool shows real text for each; (d) avoid repeated property-type scans on the gate path if cheap to share; (e) record in BUILD-LOG for the release notes that results stored before the stamp change read as stale after upgrade.
  Acceptance: tests for (a) on a variant page, (b) with a non-first default language, and (c) for at least two built-in checks; Checks tab and gate unchanged for invariant pages.
  depends-on: T23
- [x] **T24** - Wording: "a SEO title" should be "an SEO title". Pick the article by sound for common initialisms (letters said one by one, like SEO, URL, FAQ, HTML), keep "a user", "a UI"-style cases right, and keep the plural rule.
  Acceptance: unit tests for SEO, URL, FAQ, HTML, user, unicorn, hour, and the existing cases.
- [x] **T25** - Frontend: (a) the stray UmbValidationContext error in tests or the console: find the cause and fix it if the app has it; (b) `expect(el).to.equal(null)` hangs instead of failing; change those tests to a form that fails fast; (c) the e2e `waitForResponse` is set up after the action that triggers it; start waiting before the action; (d) check the `--color-standalone` override is needed and matches UUI, and remove it if not. (e) the run progress bar can jump backwards on a multi-culture page (found in T23a review); keep it moving forward only, with a test.
  Acceptance: `npm test` and e2e pass; no UmbValidationContext error in the test output.
- [x] **T25a** - Run progress leftovers from T25 review: (a) on a multi-culture run the bar reaches "N of N" early because counts are per culture; report one whole-run done/total from the server and show that; (b) the first "0 of N" update is dropped; show it.
  Acceptance: tests for a multi-culture run's progress (server and client) and for the first update.
  depends-on: T25
- [x] **T26** - Tidy-ups: make the summary types internal unless something outside needs them public (state why if kept); remove the duplicate `IsSkipped` in the summary builder (use `ContentCheckLocations`); mark the old hub constructor `[Obsolete]` with the removal version; share the repeated route attributes; rename the badge context to what it holds; move `ContentCheckToolRefusal` next to the tools that use it; remove code comments that link to `docs/guard-spec.md` or other repo files, and say the reason inline. Also from T23a: clear stored results for a language when that language is deleted (with a test), and make RequiredProperty's listed default instruction use the same wording as its run-time instruction.
  Acceptance: build, format and all tests pass; no code comment links to a repo file.
- [x] **T27** - Tests: a test using Umbraco.AI's real `IUmbracoWriteAuthorizer (Update, since T21)` for `run_content_checks` (allowed and denied); make the e2e tests create the content they need instead of relying on the demo seed.
  Acceptance: the new tests pass; e2e passes on a fresh demo site.
- [x] **T27a** - Bug found in T27: stored results are never removed when a document is deleted (no handler for content being deleted or emptied from the recycle bin), so orphan rows build up. Remove a document's stored results when it is deleted for good (not when moved to the recycle bin), through the result service's internal maintenance seam, on SQL Server and SQLite. Also the T27 review suggestions: check `response.ok()` on policy deletes in the e2e fixture, drop the unreachable branch in `document-checks.spec.ts` (around lines 76-78), and make the 180 s setup limit one constant.
  Acceptance: a persistence or integration test that deleting a document removes its results and trashing it keeps them; e2e leaves no result rows behind.
  depends-on: T27
- [x] **T28** - Docs and demo: update SPEC.md (remove `IsCountedAsFailing`, add `namesBlock` to the item shape and R7's no-number block names, the 404 from T22); fix T27's plan wording (IUmbracoReadAuthorizer is now IUmbracoWriteAuthorizer, Update) and mark DECISION-LOG entries that later entries replaced as superseded; refresh the old details mockup to match the built screen (or move it to mockups/later with a note); fix the demo site's missing testimonial partial view in the demo setup so the front end renders.
  Acceptance: SPEC matches the code; the demo front end Home returns 200. Also from T27a review: check the response status of `api.document.delete` in the e2e `checks-content.ts` (around line 187), and make `ContentDeletedResultsHandler` delete all keys in one call when a large recycle bin is emptied (or say in one line why per-item is fine).
