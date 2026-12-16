[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/tree/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign) | [Build log](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/BUILD-LOG.md)

> [!IMPORTANT]
> **11 choices were made without you.** Please check each one.
>
> **1. Design: summary types are public API**\
> Plan said: `IContentCheckSummaryBuilder` is internal\
> Built: [`CheckSummary`, its row, place, path step and state types, and the builder interface are public](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Summary/CheckSummary.cs#L6), because the public summary controller takes the builder and MVC only finds public controllers. The builder class stays internal. T26 looked again and kept this.
>
> - **A. Keep them public, and treat them as public API from the first release** *(recommended)*
> - B. Keep them public but mark them "may change" in their docs until v19
>
> **2. Design: new member on `IContentCheckSnapshot`**\
> Plan said: Nothing about the snapshot interface\
> Built: [`GetPropertyName(alias)`, with a default that returns null](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Core/Checks/IContentCheckSnapshot.cs#L74), so a row reads "Add a meta description", not "Add a metaDescription". Existing implementers don't break.
>
> - **A. Keep it** *(recommended)*
> - B. Remove it and look the name up inside `RequiredPropertyCheck` from the content type
>
> **3. Design: six response fields the first spec didn't list**\
> Plan said: `blocksPublish` and `notEvaluatedCount` only (T28 later added the rest to SPEC.md to match the code)\
> Built: [`skippedMandatoryCount`, `blocksPublishFromSkipped`, `blocksPublishFromNotEvaluated` and `canRun`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Api/Management/CheckSummary/Models/CheckSummaryResponseModel.cs#L56) on the summary, and [`namesBlock`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Api/Management/CheckSummary/Models/CheckSummaryItemResponseModel.cs#L60) on each row. All additive. `docs/management-api-ui-spec.md` still lists none of these five.
>
> - **A. Keep them, and add them to the API doc** *(recommended)*
> - B. Fold the two `blocksPublishFrom*` flags into one "reason" field
>
> **4. Design: SQLite saves take turns and retry**\
> Plan said: fix "database is locked" so a save waits or retries; keep SQL Server unchanged\
> Built: [on SQLite only, one save at a time across the app (a static gate), retried up to 12 times on busy or locked](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Persistence/Checks/EFCoreContentCheckResultRepository.cs#L16). The gate is per process, so two app instances on one SQLite file can still clash.
>
> - **A. Keep it: SQLite sites run one instance** *(recommended)*
> - B. Drop the gate and rely on retries alone
>
> **5. Behavior: who can start checks on one page or several**\
> Plan said: you chose "starting a check needs Update on the page"; nothing about section access\
> Built: [one page needs Update alone; several pages need Update on every page plus Content Checks section access](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Authorization/ContentChecksRunAccess.cs#L55). Anyone who may start a run may also watch it.
>
> - **A. Keep it: editors check their own page, bulk runs stay with section users** *(recommended)*
> - B. Update on every page is enough, with no section check for several pages
>
> **6. Behavior: a run on a multi-language page checks every language**\
> Plan said: store and read results by the same culture (T23a)\
> Built: [a run evaluates once per available culture and stores each set under it](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Runs/ContentCheckItemEvaluator.cs#L110). One click on a page with 5 languages runs metered AI checks 5 times. Segments are not stored apart.
>
> - **A. Keep it: every language tab shows fresh results** *(recommended)*
> - B. Check only the language the editor is looking at, and show the others as Not checked yet
>
> **7. Behavior: a whole-page result inside a row with places**\
> Plan said: Nothing about mixing the two\
> Built: [when one check has both a whole-page result and field results, they merge into one row and the whole-page one adds no place](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web/Summary/ContentCheckSummaryBuilder.cs#L203). A row with only a whole-page result now reads "Whole page".
>
> - **A. Keep it: the row still lists every field to fix** *(recommended)*
> - B. Add a "Whole page" place to the row's list
>
> **8. UI: admins always see the summary box at the foot**\
> Plan said: All passed is the plain card; Show details sits on the passed line\
> Built: [admins see the box with Show details even when nothing passed, or on an all-passed page](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/components/checks-foot.element.ts#L54). Editors see the plan's version.
>
> - **A. Keep it: admins can always reach the details** *(recommended)*
> - B. Show the box only when something passed
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/mockups/checks-states.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-all-passed.png?raw=true) |
>
> **9. UI: a block with no text is named by its type alone**\
> Plan said: fallback name is the first short text, else "{type name} {index}" (first SPEC R7; T28 changed SPEC to match)\
> Built: [first short text, else the type name with no number](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Core/Policies/ContentCheckLocationNames.cs#L280), such as "Add a caption to “Image Row”". Two such blocks of one type read the same.
>
> - **A. Keep it: an editor never sees a block's number anywhere else** *(recommended)*
> - B. Add the number back
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/mockups/checks-view.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-row-text-width-after.png?raw=true) |
>
> **10. UI: plurals are guessed from spelling**\
> Plan said: Nothing about grammar in row text\
> Built: [plurals by plain rules](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/src/Umbraco.Community.ContentChecks.Core/Checks/EnglishWording.cs#L85), so an odd plural such as "2 childs" is possible. "a" or "an" now goes by sound (T24), so "an SEO title".
>
> - **A. Keep it: simple, and the check suite will replace this wording** *(recommended)*
> - B. Add a short list of irregular plurals
>
> **11. Behavior: agent tool counts block and whole-page results per language**\
> Plan said: Nothing about variants in `run_content_checks`\
> Built: [only results on a top-level field that does not vary by language are counted once](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/%s/src/Umbraco.Community.ContentChecks.AI/Tools/RunContentChecksCultureScope.cs#L56); block results and whole-page results are counted once per language, because block fields and rendered pages can differ by language and the tool cannot tell otherwise. A shared block or whole-page failure can therefore show once per language.
>
> - **A. Keep it: never hides a failure in one language** *(recommended)*
> - B. Count identical whole-page and block results once, at the risk of hiding a failure that is only real in one language

## Why the change

On pages with nested blocks the Checks tab became a long report, so editors couldn't tell what to fix first or where; it now shows a short to-do list with what must be fixed before publishing at the top, and the AI agent tools report the same way.

## What it looks like

**Where to find it:** Content › any document › Checks tab (the tab's badge shows the count from any tab)

**Who can see it:** anyone who can browse the document sees its saved results. Check now and Check again need Update on the page. Show details needs access to the Content Checks section.

| Before | After |
|---|---|
| ![Checks view before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-view-before.png?raw=true) | ![Checks view after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-row-text-width-after.png?raw=true) |

Opening a row that's merged from several places.

![Checks view: expanding a row](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-view-expand.gif?raw=true)

**Row text and open rows** ("Add an answer to 2 FAQ items", each place named by its block)

| Before | After |
|---|---|
| ![Row text before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-row-text-before.png?raw=true) | ![Row text after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-row-text-after.png?raw=true) |

**Tab badge**

| Before | After |
|---|---|
| ![Tab badge before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-tab-badge-before.png?raw=true) | ![Tab badge after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-tab-badge-after.png?raw=true) |

**Checks that wait for the must-fix items**

| Before | After |
|---|---|
| ![Skipped checks before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-skipped-before.png?raw=true) | ![Skipped checks after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-skipped-must-fix-after.png?raw=true) |

**Not checked yet, a page that isn't saved yet, and a page with no checks**

The no-checks shot was taken before the cards went full width; the card itself is unchanged.

| Before | After |
|---|---|
| ![Never checked before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-never-checked-before.png?raw=true) | ![Never checked after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-never-checked-after.png?raw=true) |
| ![Unsaved before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-empty-unsaved-before.png?raw=true) | ![Unsaved after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-empty-unsaved-after.png?raw=true) |
| ![No checks before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-no-checks-before.png?raw=true) | ![No checks after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-no-checks.png?raw=true) |

**Other states**

| | |
|---|---|
| ![All passed](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-all-passed.png?raw=true) | ![Checking](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-checking.png?raw=true) |
| ![Changed since](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-changed-since.png?raw=true) | ![Unsaved changes](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-unsaved-changes.png?raw=true) |
| ![Couldn't load](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-state-couldnt-load.png?raw=true) | |

**What's checked (an AI rubric row)**

![What's checked](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-whats-checked.png?raw=true)

**Show details (admins):** failures first, a Level column, and a dashed "Not checked" pill

| Before | After |
|---|---|
| ![Details before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-details-before.png?raw=true) | ![Details after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/screenshots/checks-details-t16h-after.png?raw=true) |

## How to verify

On the demo site, https://127.0.0.1:44300, signed in as `admin@example.com` / `password1234`.

1. Open Content › Home › Checks and click Check again. The card says "Fix 6 things before you publish"; Must fix and Suggestions lists show below it.
2. Read the rows. They say things like "Add an answer to 2 FAQ items" and "Add a caption to “Image Row”". No text is smaller than 12 px and the lists fill the width.
3. Look at the Content tab's badge. It equals Must fix rows plus Suggestion rows, red while anything is in Must fix.
4. Click a row showing "N places", then use Tab and Enter or Space on it. It opens and closes; each place is named by its block.
5. Click Check again with a row open. The card shows Checking with a count that only goes up, then the row is still open.
6. Read the foot of Home. It says "1 more check will run once the must-fix items are fixed", with no Try again button.
7. Click Show details. A table opens with failures first, then Not checked (a dashed pill), then passes. Level has its own column: Mandatory red, Recommended amber.
8. Open Pricing demo › Checks › Check now. Only Suggestions shows, and the gaps between cards are even. Click What's checked on the AI rubric row; the rubric text shows.
9. Open About › Checks. It shows "Not checked yet", Check now and a faded preview. Contact (no checks) shows just the "No checks for this page" card, with no faded preview.
10. Create a new page under Home and open its Checks tab before saving. It shows "Save this page to check it" and no button.
11. Edit Home, save, and open Checks. The card asks you to check again and the old lists stay.
12. Add a second language, make a page vary by culture, and check it. Switch languages in the workspace: each shows its own results, with no "Not checked yet" flash.
13. Open Copilot, pick the Content Checks Assistant and ask it to check Home in en-US. It reports 6 must fix and 3 suggestions, the same as the Checks tab, with field and block names an editor would know.
14. Sign in as a user with Browse but not Update on Home. The Checks tab shows saved results and no Check button; Show details is gone without the Content Checks section.
15. Sign in as a user with Update on Home but no Content Checks section. Check again works, and results arrive even with live updates blocked.

## Good to know

- Results stored before this PR's v2 content stamp read as stale after upgrade, so each page asks to be checked again. No migration; old rows aren't rewritten.
- Only SQLite was run. SQL Server builds and its save path is unchanged, but nothing here ran against it.
- The browser-cache fix stamps the package version into `umbraco-package.json`. That version changes per commit, so an uncommitted dev rebuild can still serve a stale entry file.
- The agent tools changed shape: `run_content_checks` entries now have editor-facing `where`, an edit `path`, `blockKey` and a `publishBlocked` answer, in place of the old alias-only `Location`. The AI project isn't released, so nothing breaks.
- Decided by you: on a page that varies by culture, `run_content_checks` checks every language when none is given and `publishBlocked` covers all of them; with a language given it adds `otherCulturesWithMustFix` (language and must-fix count, that language's own failures only). A page with N languages now costs N checks per call instead of 1. Results on a top-level field that does not vary by language are counted once; block and whole-page results are counted per language (see Your call 11). `publishBlocked` still follows guards, so it stays false where no guard covers the page; `mustFixCount` is the real signal. A page that varies by language but lists none now checks the default language, like the UI.
- `run_content_checks` needs the Content section plus Update on the page; `list_content_check_policies` needs the Content Checks section.
- Stored results are now removed when a page is deleted for good (not when it's moved to the recycle bin), and when a language is deleted.
- The speed and size goals were measured once by hand on Home (about 28 checks): summary median 10.5 ms, view 0.89 screens tall. Home is smaller than the goal's 67 checks and 41 failures, and there is no permanent test.
- Demo seeds: failing policies on Home, 19 nested blocks on Home, and a Pricing demo page. The blocks seed edits the demo's shared Home block list data type. The demo install now copies the testimonial and FAQ partial views, so the front end renders.
- Tests at HEAD: Unit 325, PersistenceIntegration 5, Integration 44, npm 205, all passing; lint, format and build clean; e2e 5 of 5 on the last run.

## Change outline

How the Checks view gets its summary and starts a run.

![Main flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/53081d49d78bf3827cb4842cc93ff403ac8c3067/docs/plans/checks-results-redesign/diagrams/main-flow.svg?raw=true)

The new endpoint, and the existing ones whose access changed. Response shape in `docs/management-api-ui-spec.md`.

```diff
 /umbraco/content-checks/management/api/v1
+GET  /check-summary/{contentKey}?culture=&segment=   # Browse on the page
 POST /evaluation                       # changed: Update on the page for one key; Update on all plus section for several; 404 for an unknown key
 GET  /evaluation/{runId}               # changed: also Browse or Update, for a one-page run (polling when live updates fail)
 hub  ContentCheckRunHub.JoinRun        # changed: also Browse or Update, for a one-page run
 GET  /check-results/{contentKey}       # unchanged: section only (Show details); the view now sends ?culture=
```

What a check result carries. Both are stored in the result JSON, so there's no migration.

```diff
 ContentCheckResult
   Status
   Message                 # stays the technical line, for Show details
+  Instruction: string?    # plain words for the editor: "Add meta description"
+  Guidance: string?       # reference text, such as the AI rubric
   Score
   Threshold
```

How results are stored and kept fresh.

```diff
 stored result
-  Culture: null on a background run      # read by exact culture, so variant pages never matched
+  Culture: one per available culture     # null only on invariant pages
-  ContentStamp: "<version>"
+  ContentStamp: "v2:<version>"           # older rows read stale and re-run
 removed when
+  a page is deleted for good
+  a language is deleted
```

What one `run_content_checks` entry gives an agent.

```diff
 RunContentChecksEntry
   CheckTypeAlias, RequirementLevel, Status, Message, Score, Threshold
+  CheckKey, CheckName
-  Location                # aliases only
+  Instruction, Guidance   # same wording as the Checks tab
+  NotEvaluatedReason
+  Path                    # where to edit, in Umbraco.AI's set_umbraco_content_value shape
+  Culture, Segment
+  BlockKey                # innermost block, or null on the page
+  Where                   # tab, field and block names an editor sees
 RunContentChecksResult
+  MustFixCount, SuggestionCount
+  PublishBlocked: bool?   # null when there's no user to resolve a guard for
+  PublishBlockedReason
```

Where the code lives.

```diff
 src/Umbraco.Community.ContentChecks.Core/
 ├── Checks/
 │   ├── ContentCheckResult.cs              # changed: Instruction, Guidance
 │   ├── IContentCheckSnapshot.cs           # changed: GetPropertyName
+│   ├── ContentDeletedResultsHandler.cs    # new: clear results when a page is deleted for good
+│   ├── LanguageDeletedResultsHandler.cs   # new: clear results of a deleted language
 │   ├── ContentCheckSnapshot.cs            # changed: culture/segment only when the field varies
+│   ├── EnglishWording.cs                  # new: a/an by sound, plurals, mid-sentence names
 │   └── Examples/RequiredPropertyCheck.cs  # changed: fills Instruction
 ├── Markup/Checks/                         # changed: alt text and H1 fill Instruction
 └── Policies/
+    ├── ContentCheckLocations.cs           # new: rules shared by gate and summary
+    ├── ContentCheckLocationNames.cs       # new: tab, field and block names, shared by UI and agent
+    ├── IGuardCoverage.cs                  # new (internal): is any guard on this content
     ├── ContentCheckResolutionService.cs   # changed: nested block values narrowed by variance
     ├── Elements/ContentCheckElementInstanceSnapshot.cs  # changed: same variance rule
     └── ContentCheckPublishGateService.cs  # changed: uses the shared rules
 src/Umbraco.Community.ContentChecks.Persistence/
 └── Checks/EFCoreContentCheckResultRepository.cs  # changed: SQLite saves take turns and retry
 src/Umbraco.Community.ContentChecks.AI/
 ├── Checks/RubricContentCheck.cs           # changed: "Instruction for editors" setting
 └── Tools/
     ├── RunContentChecksTool.cs            # changed: Update check, new result shape
+    ├── RunContentChecksEntryMapper.cs     # new (internal): result to entry
+    ├── RunContentChecksEntries.cs         # new (internal): entry records
+    ├── AgentPathSegment.cs                # new (internal): edit path step
+    ├── AgentPublishAssessment.cs          # new (internal): publishBlocked
     └── ListContentCheckPoliciesTool.cs    # changed: section check, real default instructions
 src/Umbraco.Community.ContentChecks.Web/
+├── Summary/                               # new: builder (states, lists, merging, names)
+├── Api/Management/CheckSummary/           # new: controller and response models
 ├── Api/Common/Controllers/
+│   └── ContentChecksApiControllerBase.cs  # new: base without the section policy
 ├── Api/Management/Evaluation/Controllers/ # changed: start and get-run use the run access rules
 ├── Authorization/
+│   ├── ContentChecksDocumentBrowse*.cs    # new: Browse requirement and handler
+│   ├── ContentChecksDocumentUpdate*.cs    # new: Update requirement and handler
+│   └── ContentChecksRunAccess.cs          # new: who may start or watch a run
 ├── Runs/
 │   ├── ContentCheckRunHub.cs              # changed: checks access per run
 │   └── ContentCheckItemEvaluator.cs       # changed: one evaluation per culture, whole-run progress
 src/Umbraco.Community.ContentChecks.Web.StaticAssets/
 ├── *.csproj                                    # changed: stamps package version into umbraco-package.json
 └── Client/src/document-checks/
     ├── document-checks-workspace-view.element.ts  # changed: rewritten around the summary
     ├── document-checks.workspace-context.ts       # changed: owns summary and run, waits for the active variant
+    ├── document-checks-run.ts                     # new: run that survives tab switches, polls when live updates fail
+    └── components/                                # new: card, panel, row, foot, ghost,
+                                                   #      details, block label
 tests/
+└── Umbraco.Test.ContentChecks.PersistenceIntegration/  # new: real SQLite saves and deletes
```

The backoffice view.

```text
document-checks-workspace-view
├── checks-status-card     # headline, meta line, one action (only with Update)
├── checks-ghost           # faded preview when never checked or unsaved
├── checks-panel           # Must fix, drawn only when it has rows
│   └── checks-row         # instruction, where, places when merged
│       └── block-label    # umb-ufm-render, fallback name until it renders
├── checks-panel           # Suggestions, drawn only when it has rows
├── checks-foot            # passed, couldn't check, will run later
└── checks-details         # admins: Result, Level, Check, Where; failures first
```

<details>
<summary>Checked and fine (18)</summary>

- Starting a check on an unknown page now gives 404 after the access check, as the CMS's own document endpoints do (T22).
- `list_content_check_policies` now shows each check's real default instruction, not null (T22, T23a).
- The card headline counts must-fix places; the badge and suggestions line count rows, as VIEW-1 AC1 and VIEW-5 say.
- `StartEvaluationController` changed base class and constructor; nothing is released yet, so no one breaks.
- `ContentCheckRunHub` keeps its old constructor, marked obsolete for v20.
- The section access handler reads the user from the principal, so it works inside the hub.
- Core lets Web and AI see its internals (`InternalsVisibleTo`), for the shared gate rules and guard coverage.
- The agent tool, its result records and the publish assessor are internal, so they add no public API.
- `publishBlocked` uses the gate's own failing and blocking rules plus guard resolution, so it can't disagree with the gate.
- The publish gate needed no change for the culture fix: it reads values only through the snapshots that were fixed.
- Clearing a deleted language's results goes through an internal maintenance interface, so the public result service is unchanged.
- The permanent-delete handler works per notification; the CMS sends one per document.
- Nested block values with no culture fall back to the default language, not the first stored one (T23a).
- Run progress counts the whole run across cultures and only moves forward; cultures not yet run are estimated from the current one.
- A new `contentChecksLabels` localization section holds "Whole page"; Umbraco has no matching key.
- Rows remembered as open are kept in memory per page and row and never pruned; the set stays tiny.
- Optional's blue tag overrides one UUI colour variable so it stays blue in every theme; UUI has no blue tag.
- The component test runner serves from the repo root and loads the UUI light theme, so font-size tests measure real sizes.

</details>

**Plan archived:** the plan folder moves to `docs/archive/plans/checks-results-redesign/` in this PR. The move needs no review; what it saved in `.claude/memory/` does.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3cmqMa5BFATHsfo7i5R

<!-- described-at: 62663e24288437e03801e58611fd483aae2a5e30 -->
