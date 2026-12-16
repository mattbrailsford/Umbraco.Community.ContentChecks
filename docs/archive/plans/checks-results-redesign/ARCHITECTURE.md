# Architecture: Checks results redesign

A new server endpoint turns a document's stored results into a ready-to-show summary: its state, the Must fix and Suggestions lists, and where each failure is. The Checks view draws that summary as a to-do list. Rows have no Fix button for now; jumping to the field waits for the "suggest a fix" feature.

![Main flow](./diagrams/main-flow.svg)

> [!IMPORTANT]
> **3 guesses need your OK.**
>
> 1. The summary endpoint is allowed for any user with Browse permission on that document, and starting (or watching) a single-document run for any user with Update permission on it, not only users with Content Checks section access. Everything else stays behind section access.\
>    *If not:* editors without the section still get 403s, and the redesign only helps admins.
> 2. Block names are drawn in the browser with the CMS's own `umb-ufm-render`, fed the block's label template (from the server) and its current values (from the open document). The server also sends a fallback name: the first short text value, else "Type N".\
>    *If not:* we show only the server fallback, which won't match what editors see in the block list.
> 3. Markup checks (alt text, H1) stay "Whole page" rows in this feature. Tracing an image back to its block is a later feature.\
>    *If not:* this feature grows a trace-back step for media keys and image URLs.

## Decisions
- **A server-side summary model**, not grouping in the browser. Grouping, merging, ordering and label lookup are testable in C# and shared with the tab badge.
- **A new endpoint next to the old ones**, not a changed response. The existing results endpoint stays as the admin "Show details" source and for the AI tools.
- **`run_content_checks` on a page that varies by culture.** With no culture it evaluates every available culture and merges them: entries keep their `culture`, the counts are summed, and `publishBlocked` is judged across all cultures together (true if a guard would block any of them; with no guard it stays false, so `mustFixCount` is the real signal). A result is shared, and taken from the first culture's pass only (reported with no culture), only when it has no block path and every target is a top-level page property that does not vary by culture; the target's own culture is ignored because checks stamp the run's culture on every target. Whole-page results and results inside blocks count per culture, since that content can differ by culture. A culture-varying page with no available cultures is checked in the default language. With a culture it reports that culture alone, plus `otherCulturesWithMustFix` (`[{ culture, mustFixCount }]`, empty when none, counting only each culture's own results, not shared ones) from one extra evaluation per other culture. Invariant pages and segments behave as before. The tool evaluates fresh and does not read stored results, so what it says matches the content now.
- **An optional `Instruction` on `ContentCheckResult`**, not a rewrite of `Message`. `Message` stays the technical line for details; `Instruction` is what an editor should do. Stored as part of the result JSON, so no migration. Wave 1 criterion results carry their own `Instruction`. The builder reads instruction, message and targets per finding, so criterion results become rows without a summary rewrite.
- **All passed and No checks are a plain status card**, built only from what the main screen already needs. Nothing on the server exists just for them, so a later redesign of those two states adds rather than removes.
- **No Fix button yet.** Opening the field waits for "suggest a fix", so we build it once, for that. The deep-link spike result stays on file for it. `places` keeps each place's full path so it can be added without a server change.
- **Merged rows expand in place**, not in a sidebar modal. Less to build, and no panel to lock in before "suggest a fix" is designed.
- **Live requirement level**, as the current results endpoint does. A policy edit changes Must fix vs Suggestion at once, without re-checking.

## What changes

**Core** (`src/Umbraco.Community.ContentChecks.Core`)

```text
Checks/
  ContentCheckResult.cs          # add Instruction (string?)
  Examples/RequiredPropertyCheck.cs   # fill Instruction
Markup/Checks/
  ImageAltTextCheck.cs           # fill Instruction
  H1HeadingCheck.cs              # fill Instruction
```

**AI** (`src/Umbraco.Community.ContentChecks.AI`)

```text
Checks/RubricContentCheck.cs     # fill Instruction from the admin instruction (else a fallback), and Guidance from the rubric
```

**Server** (`src/Umbraco.Community.ContentChecks.Web`)

```text
Api/Management/CheckSummary/
  Controllers/CheckSummaryControllerBase.cs        # route, document Browse auth
  Controllers/ByContentKeyCheckSummaryController.cs
  Models/CheckSummaryResponseModel.cs              # shapes: SPEC
  Models/CheckSummaryItemResponseModel.cs
  Models/CheckSummaryPlaceResponseModel.cs
Summary/
  IContentCheckSummaryBuilder.cs                   # internal
  ContentCheckSummaryBuilder.cs                    # states, lists, merge, order, labels
Api/Management/Evaluation/Controllers/StartEvaluationController.cs   # allow Update for one document
Runs/ContentCheckRunHub.cs                         # same auth for watching that run
Authorization/                                     # document Browse requirement + handler
Constants.cs                                       # CheckSummary route and group
```

**Backoffice** (`src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks`)

```text
document-checks-workspace-view.element.ts   # rewritten: loads summary, picks state
components/
  checks-status-card.element.ts             # mark, headline, meta, one action
  checks-panel.element.ts                   # uui-box with dot headline
  checks-row.element.ts                     # text, where, expandable list of places
  checks-details.element.ts                 # admin table, from the old results endpoint
  block-label.element.ts                    # umb-ufm-render with fallback
document-checks-badge.workspace-context.ts  # reads counts from summary
../api/                                     # regenerated client
```

**Tests** (`tests/Umbraco.Test.ContentChecks.Unit`)

```text
Summary/CheckSummary*Tests.cs                     # one file per story, every requirement in SPEC
```

- **Localization:** the screen's fixed text goes into the package's `en` localization file, if it has one by build time; otherwise plain strings, matching today's view.
- **Permissions:** "Show details" renders only when the current user has the Content Checks section.

Not touched: persistence (result JSON gains one optional field, no migration), Deploy and uSync (no new entity), search index (nothing indexed), cache refreshers (summary is built per request from existing caches), publish gate (uses results, not the summary).

## Data model

None. The summary is built per request from stored results, live policy resolution, and content type data from `IContentTypeService`.
