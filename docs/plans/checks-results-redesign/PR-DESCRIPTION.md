[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/tree/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign) | [Build log](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/BUILD-LOG.md)

> [!IMPORTANT]
> **7 choices were made without you.** Please check each one.
>
> **1. Design: summary types are public API**\
> Plan said: `IContentCheckSummaryBuilder` is internal\
> Built: [`CheckSummary`, its row, place, path step and state types, and the builder interface are public](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Web/Summary/CheckSummary.cs#L6), because the public controller takes them. The builder class stays internal.
>
> - **A. Keep them public, and treat them as public API from the first release** *(recommended)*
> - B. Keep them public but mark them "may change" in their docs until v19
>
> **2. Design: new member on `IContentCheckSnapshot`**\
> Plan said: Nothing about the snapshot interface\
> Built: [`GetPropertyName(alias)`, with a default that returns null](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Core/Checks/IContentCheckSnapshot.cs#L74), so "Add a pageTitle" can read "Add page title". Existing implementers don't break.
>
> - **A. Keep it** *(recommended)*
> - B. Remove it and look the name up inside `RequiredPropertyCheck` from the content type
>
> **3. Design: four response fields the spec doesn't list**\
> Plan said: `blocksPublish` and `notEvaluatedCount` only\
> Built: [`skippedCount`, `skippedMandatoryCount`, `blocksPublishFromSkipped`, `blocksPublishFromNotEvaluated`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Web/Api/Management/CheckSummary/Models/CheckSummaryResponseModel.cs#L51), all additive, for your skipped-check wording. `docs/management-api-ui-spec.md` lists only `skippedCount`.
>
> - **A. Keep them, and add the other three to the API doc** *(recommended)*
> - B. Fold the two `blocksPublishFrom*` flags into one "reason" field
>
> **4. Behavior: starting a run on an unknown page**\
> Plan said: Nothing about an unknown key on start\
> Built: [any backoffice user gets 201 and an empty run](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Web/Api/Management/Evaluation/Controllers/StartEvaluationController.cs#L68), as the CMS's own Browse check passes unknown keys. The summary endpoint gives 404.
>
> - **A. Return 404 for an unknown key on start too** *(recommended)*
> - B. Leave it: the run does nothing
>
> **5. Behavior: required fields inside blocks use the alias**\
> Plan said: Never aliases, unless a name is missing (R6)\
> Built: [a required field in a block reads "Add pageTitle"](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Core/Checks/Examples/RequiredPropertyCheck.cs#L97), because block snapshots carry no field names. Top-level fields read "Add page title".
>
> - **A. Keep it until the check suite replaces this example check** *(recommended)*
> - B. Give block snapshots their element type's field names now
>
> **6. Behavior: a whole-page result inside a row with places**\
> Plan said: Nothing about mixing the two\
> Built: [when one check has both a whole-page result and field results, they merge into one row and the whole-page one adds no place](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Web/Summary/ContentCheckSummaryBuilder.cs#L171)
>
> - **A. Keep it: the row still lists every field to fix** *(recommended)*
> - B. Show the whole-page result as its own "Whole page" row
>
> **7. UI: admins always see the summary box at the foot**\
> Plan said: All passed is the plain card; Show details sits on the passed line\
> Built: [admins see the box with Show details even when nothing passed, or on an all-passed page](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/components/checks-foot.element.ts#L57). Editors see the plan's version.
>
> - **A. Keep it: admins can always reach the details** *(recommended)*
> - B. Show the box only when something passed
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/mockups/checks-view.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-view-after.png?raw=true) |

## Why the change

On pages with nested blocks the Checks tab became a long report, so editors couldn't tell what to fix first or where; it now shows a short to-do list with what must be fixed before publishing at the top.

## What it looks like

**Where to find it:** Content › any document › Checks tab (the tab's badge shows the count from any tab)

**Who can see it:** anyone who can browse the document. Show details needs access to the Content Checks section.

| Before | After |
|---|---|
| ![Checks view before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-view-before.png?raw=true) | ![Checks view after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-view-after.png?raw=true) |

Opening a row that's merged from several places.

![Checks view: expanding a row](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-view-expand.gif?raw=true)

**Tab badge**

| Before | After |
|---|---|
| ![Tab badge before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-tab-badge-before.png?raw=true) | ![Tab badge after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-tab-badge-after.png?raw=true) |

**Checks that wait for the must-fix items**

| Before | After |
|---|---|
| ![Skipped checks before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-skipped-before.png?raw=true) | ![Skipped checks after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-skipped-must-fix-after.png?raw=true) |

**Not checked yet, and a page that isn't saved yet**

| Before | After |
|---|---|
| ![Never checked before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-never-checked-before.png?raw=true) | ![Never checked after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-never-checked-after.png?raw=true) |
| ![Unsaved before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-empty-unsaved-before.png?raw=true) | ![Unsaved after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-empty-unsaved-after.png?raw=true) |

**Other states**

| | |
|---|---|
| ![All passed](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-all-passed.png?raw=true) | ![No checks](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-no-checks.png?raw=true) |
| ![Checking](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-checking.png?raw=true) | ![Changed since](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-changed-since.png?raw=true) |
| ![Unsaved changes](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-unsaved-changes.png?raw=true) | ![Couldn't load](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-state-couldnt-load.png?raw=true) |

**What's checked (an AI rubric row) and Show details (admins)**

![What's checked](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-whats-checked.png?raw=true)

![Show details](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/screenshots/checks-details.png?raw=true)

## How to verify

On the demo site, https://127.0.0.1:44300, signed in as `admin@example.com` / `password1234`.

1. Open Content › Home › Checks and click Check again. The card says how many things to fix; Must fix and Suggestions lists show below it.
2. Look at the Content tab's badge. It equals Must fix rows plus Suggestion rows, red while anything is in Must fix.
3. Click a row showing "N places", then use Tab and Enter or Space on it. It opens and closes; each place is named by its block's label.
4. Click Check again with a row open. The card shows Checking, then the row is still open.
5. Read the foot of Home. It says "1 more check will run once the must-fix items are fixed", with no Try again button.
6. Click Show details. A table of every result opens below the lists.
7. Open Pricing demo › Checks › Check now, then What's checked on the AI rubric row. The rubric text shows.
8. Open About › Checks. It shows "Not checked yet", Check now and a faded preview.
9. Create a new page under Home and open its Checks tab before saving. It shows "Save this page to check it" and no button.
10. Edit Home, save, and open Checks. The card asks you to check again and the old lists stay.
11. Sign in as a user with Browse on Home but no Content Checks section (the build used `testusera`). Home's Checks tab and Check again work; Show details is gone.

## Good to know

- Users with only Browse on a page can now start a run on it, and that run includes metered AI checks.
- Saving results on SQLite can hit "database is locked" (up to 30 s); a failed save ends on "Not checked yet" with a toast. Left as a follow-up.
- The speed and size goals were measured once by hand on Home (about 28 checks): summary median 10.5 ms, view 0.89 screens tall. Home is smaller than the goal's 67 checks and 41 failures, and there is no permanent test.
- Three demo seeds were added: failing policies on Home, 19 nested blocks on Home, and a Pricing demo page. The blocks seed edits the demo's shared Home block list data type.
- The publish gate now shares its missed-check rule with the summary (`ContentCheckLocations`), so the two can't disagree.

## Change outline

How the Checks view gets its summary and starts a run.

![Main flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/435524b906062d8508d05ddefc6bd0498e8d8ea4/docs/plans/checks-results-redesign/diagrams/main-flow.svg?raw=true)

The new endpoint, and two existing ones that now accept a Browse-only user for one page. Response shape in `docs/management-api-ui-spec.md`.

```diff
 /umbraco/content-checks/management/api/v1
+GET  /check-summary/{contentKey}?culture=&segment=   # Browse on the page
 POST /evaluation                       # changed: also Browse, for exactly one key
 hub  ContentCheckRunHub.JoinRun        # changed: also Browse, for a one-page run
 GET  /check-results/{contentKey}       # unchanged: section only (Show details)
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

Where the code lives.

```diff
 src/Umbraco.Community.ContentChecks.Core/
 ├── Checks/
 │   ├── ContentCheckResult.cs              # changed: Instruction, Guidance
 │   ├── IContentCheckSnapshot.cs           # changed: GetPropertyName
 │   └── Examples/RequiredPropertyCheck.cs  # changed: fills Instruction
 ├── Markup/Checks/                         # changed: alt text and H1 fill Instruction
 └── Policies/
+    ├── ContentCheckLocations.cs           # new: rules shared by gate and summary
     └── ContentCheckPublishGateService.cs  # changed: uses the shared rules
 src/Umbraco.Community.ContentChecks.AI/Checks/
 └── RubricContentCheck.cs                  # changed: "Instruction for editors" setting
 src/Umbraco.Community.ContentChecks.Web/
+├── Summary/                               # new: builder (states, lists, merging, names)
+├── Api/Management/CheckSummary/           # new: controller and response models
 ├── Api/Common/Controllers/
+│   └── ContentChecksApiControllerBase.cs  # new: base without the section policy
 ├── Api/Management/Evaluation/Controllers/
 │   └── StartEvaluationController.cs       # changed: section or Browse on one page
 ├── Authorization/
+│   ├── ContentChecksDocumentBrowse*.cs    # new: Browse requirement and handler
+│   └── ContentChecksRunAccess.cs          # new: who may start or watch a run
 └── Runs/ContentCheckRunHub.cs             # changed: checks access per run
 src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/
 ├── document-checks-workspace-view.element.ts   # changed: rewritten around the summary
 ├── document-checks-badge.workspace-context.ts  # changed: owns summary and run
+├── document-checks-run.ts                      # new: run that survives tab switches
+└── components/                                 # new: card, panel, row, foot, ghost,
+                                                #      details, block label
```

The backoffice view.

```text
document-checks-workspace-view
├── checks-status-card     # headline, meta line, one action
├── checks-ghost           # faded preview when never checked or unsaved
├── checks-panel           # Must fix
│   └── checks-row         # instruction, where, places when merged
│       └── block-label    # umb-ufm-render, fallback name until it renders
├── checks-panel           # Suggestions
├── checks-foot            # passed, couldn't check, will run later
└── checks-details         # admins: every result, from /check-results
```

<details>
<summary>Checked and fine (8)</summary>

- The card headline counts must-fix places; the badge and suggestions line count rows, as VIEW-1 AC1 and VIEW-5 say.
- `StartEvaluationController` changed base class and constructor; nothing is released yet, so no one breaks.
- `ContentCheckRunHub` keeps its old constructor, marked obsolete for v20.
- The section access handler now reads the user from the principal, so it works inside the hub.
- Core lets Web see its internals (`InternalsVisibleTo`), for the shared gate rules.
- A page with two H1s has no instruction and falls back to the check's name (guess 5).
- Rows remembered as open are kept in memory per page and row and never pruned; the set stays tiny.
- Integration tests got a new global setup so `UmbracoTestServerTestBase` boots, plus an OpenAPI document test.

</details>

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3cmqMa5BFATHsfo7i5R

<!-- described-at: 435524b906062d8508d05ddefc6bd0498e8d8ea4 -->
