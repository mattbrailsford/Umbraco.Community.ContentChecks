# Spec: Checks results redesign

> [!IMPORTANT]
> **7 guesses need your OK.**
>
> 1. Must fix is a Fail on a Mandatory check. Suggestions are a Fail on a Recommended or Optional check, plus a Warn on any check (any level), Recommended first. This matches what the publish gate blocks (`ContentCheckLocations.CountsAsFailing`). NotEvaluated stays out of both lists (guess 6).\
>    *If not:* Optional moves to "Show details" only.
> 2. Rows merge by row `key` (the check today; check + criterion once criteria exist): the same check failing in 2+ places is one row that expands to list the places. Same for Must fix and Suggestions.\
>    *If not:* Must fix rows never merge, so each problem is its own line.
> 3. Rows are in page order: tab order, then property order, then block order. Rows with no property ("Whole page") go last in their list.\
>    *If not:* sort by check name.
> 4. "Changed since" means the saved document differs from the stamp of the last run. Unsaved edits in the open editor are a separate note on the card.\
>    *If not:* we compare against unsaved values too, which needs the browser to compute stamps.
> 5. A row with no instruction from its check shows the check's own name, else the check type's name.\
>    *If not:* it shows the technical `Message`.
> 6. "Not evaluated" results are counted on the summary line ("1 couldn't be checked right now"), never as passed or failed, whatever the fail-open setting.\
>    *If not:* fail-closed ones join Must fix.
> 7. Targets: the summary endpoint answers in under 300 ms for the demo Home page (19 blocks, 67 checks) on a dev machine, and a page with 41 failures in 14 places fits in 2 screen heights before "What we checked".\
>    *If not:* name the numbers you want, or drop them.

## Endpoints
Base path: `/umbraco/content-checks/management/api/v1`

**`GET /check-summary/{contentKey}?culture=&segment=`** the editor-facing summary of the last run
- **200** `CheckSummaryResponseModel`
- **403** the user can't browse this document
- **404** no such document

```text
CheckSummaryResponseModel
  state: NoChecks | NeverChecked | Checked
  checkedAtUtc: datetime?
  isStale: bool                     # saved document changed since the run
  mustFix: CheckSummaryItem[]
  suggestions: CheckSummaryItem[]
  passedCount: int
  notEvaluatedCount: int
  blocksPublish: bool               # publish would be blocked: see R11
  totalCount: int

CheckSummaryItem
  key: string                       # row identity; today the checkKey, later check + criterion
  checkKey: guid
  checkTypeAlias: string
  instruction: string               # plain words, never empty (R5)
  guidance: string | null           # reference text the editor can open, e.g. the rubric (R12)
  where: string[]                   # ["Pricing", "FAQ", "Pricing questions"]
  places: CheckSummaryPlace[]       # 1 = plain row, more = expandable row
  isWholePage: bool                 # no property: places is empty
  namesBlock: bool                  # one block place on an "Add ..." row: the view appends ' to "<block label>"'

CheckSummaryPlace
  propertyAlias: string
  culture: string?
  tabAlias: string?                 # tab holding the top-level property
  path: { propertyAlias, elementKey, labelTemplate?, fallbackLabel }[]
  advice: string?                   # per-place line when the row is expanded
```

**`POST /evaluation`** starts a run, and the run hub streams it.
- Starting a run on one document needs Update permission on it (no section needed). A run over several documents needs Update on all of them plus Content Checks section access.
- Watching a run (the hub, and the `GET /evaluation/{runId}` poll fallback) needs Content Checks section access, or Browse or Update permission for a run on one document, so anyone who can start a run can watch it.
- **404** any requested document key doesn't exist (checked after authorization; nothing is evaluated)
- **403** the user lacks the access above (starting, or polling a run). The hub has no status code: it refuses `JoinRun` with `HubException("Forbidden")`.

The summary response also carries `canRun` (the user may start a check), `skippedCount`, `skippedMandatoryCount`, `blocksPublishFromSkipped` and `blocksPublishFromNotEvaluated` (`blocksPublish` is their OR).

## Rules
- **R1** `state` is `NoChecks` when resolution finds no checks for the document, `NeverChecked` when checks exist but nothing is stored, else `Checked`.
- **R2** Stored results whose check no longer resolves are dropped, as today.
- **R3** Must fix and Suggestions follow guess 1. Pass and NotApplicable count toward `passedCount`.
- **R4** Merging follows guess 2; rows with the same `key` merge, each target becomes a place. A merged item's `where` is the common part of its targets' paths.
- **R5** `instruction` is the result's `Instruction`, else per guess 5.
- **R6** `where` uses tab and property names from the content type and element types, and the block's `fallbackLabel` for block steps. Never aliases, unless a name is missing.
- **R7** `fallbackLabel` is the block's first non-empty short text value (40 characters, cut with "…"), else the element type name, with no number.
- **R8** Order follows guess 3.
- **R9** `isStale` is true when the saved document's stamp differs from the stored run's.
- **R10** Users without Browse on the document get 403, even with section access.
- **R11** `blocksPublish` is true when the check couldn't be checked (NotEvaluated, or no fresh result), its `NotEvaluatedPolicy` is FailClosed, and the Guard resolves Block for the current user at the check's requirement level. Reuse `IGuardResolutionService` (or the gate service); do not re-derive the rule. Level alone decides nothing: with no guard, or no BlockAt on the matching rule, it is false.

- **R12** `guidance` is the result's `Guidance`. A merged row keeps it only when every place shares the same text, else null.

## Checks view: failing
Opens from the "Checks" view tab on any document.

![Checks view failing mockup](./mockups/checks-view.png)

[Mockup source](./mockups/checks-view.html)

| When | The screen |
|---|---|
| Opened | Loads the summary; card shows a loader until it arrives |
| "N places" | Expands or collapses the row's list of places |
| Check again | Starts a run; card switches to Checking |
| Run finishes | Reloads the summary and the tab badge |
| Try again (couldn't check) | Same as Check again |
| Show details | Admins only; opens the details table below |

- Rows have no buttons. Opening the field is left to the "suggest a fix" feature.
- Summary box at the foot: "N other checks look good" carries Show details (admins only), right-aligned. "N couldn't be checked" carries Try again, right-aligned, and only shows when N > 0. When `blocksPublish` is true it adds "Publishing is blocked until this can be checked."
- "Whole page" rows never expand (ARCHITECTURE guess 3).
- An empty list hides its panel. No Must fix: the card reads "No must-fix problems" with the suggestion count.
- Block names in rows are drawn by the block label renderer; until it renders, the fallback name shows.

## Expanded row
A row merged from 2+ places. Expands in place; no new screen.

- Collapsed by default. The toggle shows "N places" and an expand arrow; the whole line toggles.
- Expanded: one line per place, named by its block label (or the field's name for a top-level property), with its `advice` underneath when there is one.
- Places are in page order, as rows are (guess 3).
- Places are never deduped or keyed by field path alone; two places in the same field stay two places (Wave 1 adds an element locator).
- Expanded rows stay open after Check again if the row is still there.

## Show details
Admins only. Opens a table below the panels, in any state.

![Show details mockup](./mockups/later/checks-all-pass-details.png)

[Mockup source](./mockups/later/checks-all-pass-details.html)

This mockup is older than the built screen (the details level column, tag colours and Not checked pill changed after it). Treat it as a rough guide; the built screen is the truth.

- Lists every result: check type and check, where (aliases), level, status and `Message`. It reads the existing results endpoint.
- The table sits straight on the page, with no box or "Details" heading round it.

## Checks view: other states
![Other states mockup](./mockups/checks-states.png)

[Mockup source](./mockups/checks-states.html)

- **All passed** and **No checks apply** are a plain card only, from fields the summary already has (`state`, `totalCount`). A fuller design for both is parked in `mockups/later/`.
- **Never checked:** Check now starts a run. No panels.
- **Checking:** progress comes from the run hub. Last results stay visible underneath. Leaving the tab doesn't stop the run.
- **Changed since:** panels show last results unchanged; the card asks to check again.
- **Unsaved changes:** a note on the card only; Check again still checks the saved version.
- **Couldn't load:** Try again reloads the summary. No panels.
- A run that fails shows the error toast the view shows today, and the card returns to its last state.

## Tab badge
- Count = Must fix rows + Suggestion rows, taken from the summary. Red if any Must fix, else orange. Hidden when 0.

## Targets
- Keyboard: every row toggle and Check again is reachable by Tab; Enter and Space expand and collapse a row.
- Speed and scale: see guess 7.
