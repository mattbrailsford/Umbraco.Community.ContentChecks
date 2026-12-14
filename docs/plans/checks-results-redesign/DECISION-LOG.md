# Decision log: Checks results redesign

- **13-11-2026** Picked layout D10 (plain to-do list, dot headings, one button per row) over grouping by place, by check, outline and hybrid layouts. Editors found the others heavy and technical. Mockups: https://claude.ai/artifact/QvAm2JHPHa7u7FhvD72GKX
- **13-11-2026** All-pass and no-checks states redone on D10's layout (D15, D16), so every state looks like one screen.
- **13-11-2026** Fix opens the CMS block editor by URL. A spike proved the routed modal path for nested Block List blocks and field focus by `umb-property` alias.
- **13-11-2026** Brief written from the design conversation instead of a separate explore step, since the problem was already worked through.
- **13-11-2026** Grouping and merging moved to a server summary model, so it can be unit-tested and shared with the tab badge.
- **13-11-2026** In-editor guidance bar (D11's "Back to checks", "1 of 4, Next") dropped from this feature: no known extension point in the block workspace modal.
- **13-11-2026** All-pass page made a compact summary: a two-column tick list in one box, with the total and Show details at its foot. Details moved to its own mockup.
- **13-11-2026** All-pass page shows counts only (fields, blocks, published page) on the card, plus one line with the pass count and Show details. Replaces the tick list: what was looked at, in editor words, beats naming check types.
- **13-11-2026** Cut scope to the main screen. All passed and No checks become a plain status card using only data the main screen needs. Their fuller designs (counts, What checks do, Set up checks, EditorName) are parked in mockups/later/ until we decide.
- **14-12-2026** Dropped the Fix button and the Review N panel. "Suggest a fix" comes next and will decide how editors get to a field, so we build that once. Merged rows now expand in place to list their places, for Must fix and Suggestions alike. Review panel mockup parked in mockups/later/.
- **14-12-2026** Show details table sits straight on the page, no box or heading round it.
- **14-12-2026** Show details moved to the "N other checks look good" row; Try again right-aligned on the "couldn't be checked" row.
- **14-12-2026** Server first, backoffice last: the view needs the generated client, which needs the endpoint (T11 blocks T12 to T17).
- **14-12-2026** The summary endpoint lands on section access first (T8) and moves to Browse in its own task (T9), so the permission change is reviewed on its own.
- **14-12-2026** Merging (T7) comes after plain-words rows (T6), because a merged row's `where` is built from the names T6 adds.
- **14-12-2026** Summary rows get a `key` (today the check key) and merge by it, so Wave 1 criterion results (docs/ootb-check-suite.md §3.1, §3.7) can become rows without a redesign. Instruction stays on the result. (feature-build, plan update, user)
- **14-12-2026** Warn goes to Suggestions on any check; Must fix is Fail on a Mandatory check only, matching what the publish gate blocks (ContentCheckPublishGateService.IsCountedAsFailing). Agreed with the check-suite proposal so Mandatory topics can hold warn-level criteria. (feature-build, plan update, user)
- **14-12-2026** The summary gets `blocksPublish`: true when a check couldn't be checked (NotEvaluated or no fresh result), is set to fail closed, and the Guard resolves Block for the current user at its level, as the publish gate decides (via IGuardResolutionService). Level alone decides nothing. The "couldn't be checked" line then says "Publishing is blocked until this can be checked." (feature-build, plan update, agent)
