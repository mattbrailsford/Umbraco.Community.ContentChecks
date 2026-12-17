# Brief: Out-of-the-box checks, Wave 1

Ship the first set of standard checks, so a site gets useful content checks on install instead of building its own. Wave 1 also lays the groundwork every later check reuses: topics made of criteria, telling editor problems from template problems, and language-aware phrase lists.

> [!IMPORTANT]
> **1 guess needs your OK.** This brief was written from the check suite proposal (`docs/ootb-check-suite.md`) and the design conversation on 14-12-2026, not from a separate interview.
>
> 1. The proposal is the brief. Its §1 to §3, the Wave 1 rows of §4 and its decisions in §8 stand as the problem, audience and scope. This file only adds what the proposal doesn't say.\
>    *If not:* run `/feature-explore` for a proper brief first.

## Why now
- Today the package ships two real markup checks (`image-alt-text`, `h1-heading`) and a required-property example. A new site has almost nothing to turn on.
- Adding checks one at a time kept re-opening the same questions (scope, who fixes it, settings). Wave 1 settles them once.

## Done when
- A policy can add Images, Headings, Link text, Broken links, Leftover placeholder text and Search appearance checks, each with its criteria switched on or off.
- An editor sees only problems they can fix. Template problems go to the log.
- Each problem says which criterion found it and, where it can, which field and block it came from.
- Generic link text and alt-text phrases work for English and Danish pages.
- A developer can add a criterion to a topic by writing one class (internal for now; used by every built-in criterion).

## Must work with
- Umbraco 18 (`[18.3.1, 18.999.999)`), SQL Server and SQLite.
- Block List and Block Grid, nested to any depth.
- Invariant and culture-variant documents.
- The results redesign (`checks-results-redesign`), which merges first.

## Unknowns
- How reliably a problem in the rendered page can be traced back to its field. A spike answers this before the plan.

## Not doing
- Waves 2 to 4 of the proposal.
- A screen for editing phrase lists. Lists are files; new languages come by pull request.
- Template-only criteria (see the proposal's §4.19).
- The image-based alt text rubric (needs image input in Umbraco.AI's Decision API).
