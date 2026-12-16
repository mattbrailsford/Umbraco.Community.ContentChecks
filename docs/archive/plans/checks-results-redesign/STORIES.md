# Stories: Checks results redesign

**11 stories, 79 acceptance criteria.** Story ids are used by `PLAN.md` and the spec files, so never renumber them.

> [!IMPORTANT]
> **3 guesses need your OK.**
>
> 1. The backoffice stories (VIEW-1 to VIEW-5) get executable specs too, which means adding a browser test setup (Playwright on Umbraco's helpers) to the repo. Today it has none.\
>    *If not:* VIEW stories are checked by a smoke test on the demo site at the end of each task, and only CORE and SUM stories get specs.
> 2. The speed target (summary under 300 ms for the demo Home page) is checked once by hand on the demo site, not by an automated test.\
>    *If not:* we add a timed integration test, which can flake on a slow CI machine.
> 3. Ready and Done below are the usual defaults. Nobody agreed them yet.\
>    *If not:* tell me what to add or drop.

**Core**

- [CORE-1](#core-1-checks-say-what-to-do) Checks say what to do, 7 AC

**Server: the summary**

- [SUM-1](#sum-1-the-summary-knows-the-pages-state) The summary knows the page's state, 7 AC
- [SUM-2](#sum-2-failures-are-split-into-must-fix-and-suggestions) Failures are split into Must fix and Suggestions, 9 AC
- [SUM-3](#sum-3-each-row-reads-in-plain-words) Each row reads in plain words, 8 AC
- [SUM-4](#sum-4-the-same-problem-shows-once-in-page-order) The same problem shows once, in page order, 7 AC
- [SUM-5](#sum-5-editors-can-see-and-run-checks-on-pages-they-can-browse) Editors can see and run checks on pages they can browse, 7 AC

**Backoffice: the Checks view**

- [VIEW-1](#view-1-the-checks-view-shows-what-to-fix) The Checks view shows what to fix, 9 AC
- [VIEW-2](#view-2-merged-rows-expand-to-list-their-places) Merged rows expand to list their places, 5 AC
- [VIEW-3](#view-3-every-state-looks-like-the-same-screen) Every state looks like the same screen, 12 AC
- [VIEW-4](#view-4-admins-can-see-the-technical-detail) Admins can see the technical detail, 4 AC
- [VIEW-5](#view-5-the-tab-badge-matches-the-list) The tab badge matches the list, 4 AC

<details>
<summary>Ready and Done</summary>

**Ready**
- Role, capability and value are all stated, and the value isn't hollow.
- Given/When/Then acceptance criteria cover the happy path.
- What's out of scope is written down.
- It passes INVEST (small enough to list every AC, and testable).

**Done**
- Every AC passes as an executable spec (via `bdd-specs`), sad paths included.
- Reviewed by the reviewer agent.
- Works on the demo site through the real Checks tab.

</details>

---

## CORE-1: Checks say what to do

As a content editor,
I want each failed check to tell me what to do in plain words,
so that I can fix it without reading a technical message.

ImageAltTextCheck and H1HeadingCheck wording is interim; Wave 1's Images and Headings topics replace both (docs/ootb-check-suite.md).

**Happy path**

AC1: Required property gives an instruction
  Given a Required property check on the field "Title"
  When the field is empty and the check runs
  Then the result's `Instruction` reads "Add title"
  And a field whose display name differs from its alias ("Meta Description" on `metaDescription`) reads "Add meta description"

AC2: Image alt text gives an instruction
  Given a page with 2 images that have no alt text
  When the Image alt text check runs
  Then the result's `Instruction` reads "Give 2 images a description for people who can't see them"

AC3: H1 heading gives an instruction
  Given a page with no H1 heading
  When the H1 heading check runs
  Then the result's `Instruction` reads "Add one main heading to the page"

AC4: The AI rubric check shows the admin's instruction
  Given a rubric check with "Instruction for editors" set to "Name the person who gave the quote."
  When the check runs and the score is below the threshold
  Then the result's `Instruction` is "Name the person who gave the quote."

AC5: Message is unchanged
  Given any of the four checks above fails
  When the check runs
  Then the result's `Message` is the same technical text as before this feature

**Sad path / edge cases**

AC6: Passing results carry no instruction
  Given any of the four checks above passes
  When the check runs
  Then the result's `Instruction` is null

AC7: Results stored before this feature still load
  Given a stored result saved without an `Instruction` field
  When it is read back
  Then it loads with `Instruction` null

AC8: The AI rubric check has a fixed fallback line
  Given a rubric check with no "Instruction for editors" set
  When the check runs and the score is below the threshold
  Then the result's `Instruction` reads "Rewrite this to meet the rubric below."

AC9: The AI rubric check lets editors see the rubric
  Given a rubric check with the rubric "Quotes must name a person."
  When the check runs and the score is below the threshold
  Then the result's `Guidance` is "Quotes must name a person."
  And a passing rubric result has no `Guidance`

---

## SUM-1: The summary knows the page's state

As a content editor,
I want the Checks tab to know whether my page has checks, was checked, or changed since,
so that I can tell at a glance whether the results are worth trusting.

**Happy path**

AC1: No checks apply
  Given a document that no policy resolves any checks for
  When the summary is requested
  Then `state` is `NoChecks`

AC2: Checks apply but nothing is stored
  Given a document with resolved checks and no stored results
  When the summary is requested
  Then `state` is `NeverChecked`

AC3: Results are stored
  Given a document with resolved checks and stored results
  When the summary is requested
  Then `state` is `Checked`

AC4: Time of the run
  Given a document checked at 14-12-2026 10:00 UTC
  When the summary is requested
  Then `checkedAtUtc` is 14-12-2026 10:00 UTC

AC5: Saved since the run
  Given a document saved after its last run
  When the summary is requested
  Then `isStale` is true

**Sad path / edge cases**

AC6: Not saved since the run
  Given a document not saved since its last run
  When the summary is requested
  Then `isStale` is false

AC7: Results for removed checks are dropped
  Given a stored result whose check no longer resolves for the document
  When the summary is requested
  Then that result is in no list and no count

---

## SUM-2: Failures are split into Must fix and Suggestions

As a content editor,
I want failures split into what I must fix and what is only suggested,
so that I know what blocks publishing.

**Happy path**

AC1: Mandatory failures are Must fix
  Given a Fail result on a Mandatory check
  When the summary is requested
  Then it is in `mustFix`

AC2: Recommended failures are Suggestions
  Given a failed result on a Recommended check
  When the summary is requested
  Then it is in `suggestions`

AC3: Optional failures are Suggestions, after Recommended
  Given a failed Optional result and a failed Recommended result
  When the summary is requested
  Then `suggestions` lists the Recommended one first

AC4: Warn is a suggestion on any check
  Given a Warn result on a Mandatory check
  When the summary is requested
  Then it is in `suggestions`, not `mustFix`

AC5: Passed and not applicable are counted as passed
  Given 3 Pass results and 1 NotApplicable result
  When the summary is requested
  Then `passedCount` is 4

**Sad path / edge cases**

AC6: Not evaluated is counted on its own
  Given a NotEvaluated result on a Mandatory check set to fail closed
  When the summary is requested
  Then `notEvaluatedCount` is 1

AC7: Not evaluated is never in a list
  Given a NotEvaluated result on a Mandatory check set to fail closed
  When the summary is requested
  Then it is in neither `mustFix` nor `suggestions`

AC8: The level is the live one
  Given a stored failure on a check that has since changed from Recommended to Mandatory
  When the summary is requested
  Then it is in `mustFix`

AC9: A fail-closed check the Guard blocks on blocks publishing
  Given a NotEvaluated result (or no fresh result) on a check set to fail closed, and the Guard resolves Block for this user at its level
  When the summary is requested
  Then `blocksPublish` is true, and false when no guard blocks this user

---

## SUM-3: Each row reads in plain words

As a content editor,
I want each row to say what to do and where, in the names I see in the editor,
so that I don't have to decode aliases.

**Happy path**

AC1: The check's instruction is used
  Given a failed result with an `Instruction`
  When the summary is requested
  Then the row's `instruction` is that text

AC2: Where uses tab and property names
  Given a failure on property `metaDescription` on tab `seo`, named "Search description" on tab "SEO"
  When the summary is requested
  Then `where` is ["SEO", "Search description"]

AC3: Where uses block labels for block steps
  Given a failure inside a block whose first short text value is "Pricing questions"
  When the summary is requested
  Then that step of `where` is "Pricing questions"

AC4: A whole-page failure has no places
  Given a failed result with no target
  When the summary is requested
  Then the row has `isWholePage` true and an empty `places` list

**Sad path / edge cases**

AC5: No instruction falls back to the check type's name
  Given a failed result with no `Instruction` on a check named "Quote must name a person"
  When the summary is requested
  Then the row's `instruction` is "Quote must name a person"

AC6: No instruction and no check name falls back to the check type's name
  Given a failed result with no `Instruction` on an unnamed Required property check
  When the summary is requested
  Then the row's `instruction` is "Required property"

AC7: Long block labels are cut
  Given a block whose first short text value is 60 characters long
  When the summary is requested
  Then its `fallbackLabel` is the first 40 characters followed by "…"

AC8: A block with no short text is named by type and position
  Given the third block of element type "Testimonial" with no short text values
  When the summary is requested
  Then its `fallbackLabel` is "Testimonial 3"

---

## SUM-4: The same problem shows once, in page order

As a content editor,
I want one row per problem, in the order the page is laid out,
so that a long page doesn't bury what matters.

**Happy path**

AC1: A check failing in 2 places is one row
  Given the same Recommended check failing in 3 testimonial blocks
  When the summary is requested
  Then `suggestions` has one row with 3 `places`

AC2: Must fix merges the same way
  Given the same Mandatory check failing in 2 feature cards
  When the summary is requested
  Then `mustFix` has one row with 2 `places`

AC3: A merged row's where is the shared part
  Given a merged row whose places are under "Content › Testimonials › Quote 1" and "Content › Testimonials › Quote 2"
  When the summary is requested
  Then its `where` is ["Content", "Testimonials"]

AC4: Each place keeps its own advice
  Given a merged row whose places have different per-result messages from an AI rubric
  When the summary is requested
  Then each place's `advice` is that place's own text

AC5: Rows follow the page
  Given failures on a property on the second tab and on a property on the first tab
  When the summary is requested
  Then the first tab's row comes first

**Sad path / edge cases**

AC6: Whole-page rows go last
  Given a whole-page failure and a property failure in the same list
  When the summary is requested
  Then the whole-page row is last

AC7: Places follow the page too
  Given a merged row with places in blocks 5, 2 and 9
  When the summary is requested
  Then its `places` are in the order 2, 5, 9

---

## SUM-5: Editors can see and run checks on pages they can browse

As a content editor without access to the Content Checks section,
I want to see and run checks on pages I can browse,
so that the Checks tab works for me and not only for admins.

**Happy path**

AC1: Browse is enough to read the summary
  Given a user with Browse on a document and no Content Checks section access
  When they request the summary for that document
  Then the response is 200

AC2: Browse is enough to start a run on that document
  Given a user with Browse on a document and no Content Checks section access
  When they start a run for that one document
  Then the run starts

AC3: Browse is enough to watch that run
  Given a user who started a run on a document they can browse
  When they connect to the run hub for that run
  Then they receive its progress

**Sad path / edge cases**

AC4: No Browse means no summary
  Given a user with Content Checks section access but no Browse on a document
  When they request the summary for that document
  Then the response is 403

AC5: No Browse means no run
  Given a user without Browse on a document
  When they start a run for that document
  Then the response is 403

AC6: Unknown document
  Given a content key that matches no document
  When the summary is requested
  Then the response is 404

AC7: Everything else still needs the section
  Given a user with Browse on a document and no Content Checks section access
  When they request the existing results endpoint for that document
  Then the response is 403

---

## VIEW-1: The Checks view shows what to fix

As a content editor,
I want the Checks tab to open on a short to-do list,
so that I can see what to fix before I publish.

**Happy path**

AC1: The card says how many things to fix
  Given a checked page with 4 Must fix places and 4 suggestions
  When the editor opens the Checks tab
  Then the card reads "Fix 4 things before you publish"

AC2: Rows show instruction and where
  Given a summary row with instruction "Shorten the search description to 160 characters" and where ["SEO", "Search description"]
  When the Checks view draws it
  Then the row shows that text with "SEO › Search description" underneath

AC3: Rows have no buttons
  Given any summary row
  When the Checks view draws it
  Then the row has no Fix or Review button

AC4: Block names use the block label
  Given a row inside a block whose element type has a label template
  When the label renders
  Then the row shows the label the block editor shows

AC5: The foot shows passed and not checked
  Given a summary with `passedCount` 61 and `notEvaluatedCount` 1
  When the Checks view draws it
  Then the foot shows "61 other checks look good" and "1 couldn't be checked right now."

**Sad path / edge cases**

AC6: An empty list hides its panel
  Given a summary with no Must fix rows and 2 suggestions
  When the Checks view draws it
  Then there is no Must fix panel

AC7: The card says there's nothing to fix
  Given a summary with no Must fix rows and 2 suggestions
  When the Checks view draws the card
  Then it reads "No must-fix problems" with the suggestion count

AC8: Fallback name shows until the label renders
  Given a row inside a block whose label has not rendered yet
  When the Checks view draws it
  Then the row shows the block's `fallbackLabel`

AC9: The foot says when publishing is blocked
  Given a summary with `notEvaluatedCount` 1 and `blocksPublish` true
  When the Checks view draws the foot
  Then the "couldn't be checked" line also reads "Publishing is blocked until this can be checked."

---

## VIEW-2: Merged rows expand to list their places

As a content editor,
I want a row that covers several places to open and list them,
so that I can find each one without a long list.

**Happy path**

AC1: Merged rows start closed
  Given a row with 3 places
  When the Checks view draws it
  Then it shows "3 places" and its places are hidden

AC2: Clicking the row opens it
  Given a closed row with 3 places
  When the editor clicks anywhere on the row
  Then the 3 places show under it, each with its name and advice

AC3: The keyboard works too
  Given a closed row with 3 places has focus
  When the editor presses Enter
  Then the places show

**Sad path / edge cases**

AC4: Open rows stay open after Check again
  Given an open row that is still in the summary after a new run
  When the run finishes and the view reloads
  Then the row is still open

AC5: Single and whole-page rows don't expand
  Given a row with 1 place or a whole-page row
  When the Checks view draws it
  Then it has no "places" toggle

---

## VIEW-3: Every state looks like the same screen

As a content editor,
I want the Checks tab to look the same whether it passed, never ran, or is running,
so that I always know where to look.

**Happy path**

AC1: Never checked
  Given a summary with `state` `NeverChecked`
  When the Checks view opens
  Then it shows a card with Check now and no panels

AC2: All passed
  Given a checked summary with no failures and `totalCount` 67
  When the Checks view opens
  Then it shows the plain card "Ready to publish" with "All 67 checks passed"

AC3: No checks apply
  Given a summary with `state` `NoChecks`
  When the Checks view opens
  Then it shows the plain "No checks apply" card and no panels

AC4: Checking shows progress
  Given a run in progress at 38 of 67
  When the Checks view shows it
  Then the card reads "38 of 67 done"

AC5: Checking keeps the last results
  Given a run in progress on a page that was checked before
  When the Checks view shows it
  Then the last results stay visible under the card

AC6: Changed since asks to check again
  Given a summary with `isStale` true
  When the Checks view opens
  Then the card asks the editor to check again

AC7: Changed since keeps the last results
  Given a summary with `isStale` true
  When the Checks view opens
  Then the panels show the last results unchanged

AC8: Unsaved changes
  Given the open document has unsaved edits
  When the Checks view shows the card
  Then the card notes that checks run on the last saved version

AC9: Run finishes
  Given a run started from Check again
  When it finishes
  Then the view reloads the summary

**Sad path / edge cases**

AC10: Couldn't load
  Given the summary request fails
  When the Checks view opens
  Then it shows the "Couldn't load" card with Try again and no panels

AC11: Run fails with a toast
  Given a run that fails
  When the failure arrives
  Then the view shows today's error toast

AC12: Run fails back to the last state
  Given a run that fails
  When the failure arrives
  Then the card returns to its last state

---

## VIEW-4: Admins can see the technical detail

As an admin with Content Checks section access,
I want to open the full technical results from the Checks tab,
so that I can see why a check passed or failed.

**Happy path**

AC1: Show details is on the passed line
  Given an admin on any checked page
  When the Checks view draws the foot
  Then Show details sits on the "other checks look good" line

AC2: Show details opens the table
  Given an admin on the Checks view
  When they click Show details
  Then a table of every result shows below, with check type and check, where, level, result and message

AC3: The table has no box round it
  Given the details table is open
  When it is drawn
  Then it sits on the page with no box or heading

**Sad path / edge cases**

AC4: Editors don't see it
  Given a user without Content Checks section access
  When the Checks view draws the foot
  Then there is no Show details button

---

## VIEW-5: The tab badge matches the list

As a content editor,
I want the Checks tab badge to show how many rows need attention,
so that I notice problems without opening the tab.

**Happy path**

AC1: The count is the rows
  Given a summary with 3 Must fix rows and 4 suggestion rows
  When the badge updates
  Then it shows 7

AC2: Red when anything must be fixed
  Given a summary with at least one Must fix row
  When the badge updates
  Then it is red

AC3: Orange for suggestions only
  Given a summary with no Must fix rows and 2 suggestion rows
  When the badge updates
  Then it is orange

**Sad path / edge cases**

AC4: Hidden at zero
  Given a summary with no rows
  When the badge updates
  Then no badge shows
