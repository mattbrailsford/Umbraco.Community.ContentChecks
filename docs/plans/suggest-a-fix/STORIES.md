# Stories: Suggest a fix

**9 stories, 80 criteria.** Story ids are used by `PLAN.md` and the spec files, so never
renumber them.

**Core: finding problems and checking values**

- [SF1](#sf1-find-a-fields-open-problems) Find a field's open problems, 8 criteria
- [SF2](#sf2-re-check-a-value-without-side-effects) Re-check a value without side effects, 9 criteria
- [SF3](#sf3-suggest-a-value-that-passes) Suggest a value that passes, 9 criteria

**AI: writing the value**

- [SF4](#sf4-write-a-value-with-ai) Write a value with AI, 11 criteria

**Management API**

- [SF5](#sf5-ask-for-a-suggestion-over-the-api) Ask for a suggestion over the API, 9 criteria
- [SF6](#sf6-know-which-places-can-be-suggested) Know which places can be suggested, 6 criteria

**Backoffice**

- [SF7](#sf7-see-a-suggest-button-on-a-failing-field) See a Suggest button on a failing field, 3 criteria
- [SF8](#sf8-read-a-suggestion-in-a-modal) Read a suggestion in a modal, 15 criteria
- [SF9](#sf9-apply-and-undo-a-suggestion) Apply and undo a suggestion, 10 criteria

<details>
<summary>Ready and Done</summary>

**Ready:** the role, the capability and the value are all stated; Given/When/Then criteria
cover the happy path; what's out of scope is said; the story passes INVEST.

**Done:** every criterion passes as an executable spec (via `bdd-specs`), sad paths
included; the reviewer passes the task; the lint and format checks pass; the smoke test on
the demo site matches the mockup for any screen the story touches.

</details>

---

## SF1: Find a field's open problems

As a backoffice editor asking for a suggestion,
I want the server to work out what's wrong with the field itself,
so that the suggestion fixes the real problems, even with unsaved edits.

Spec: R2, R3, R4. Where: `ContentCheckSuggestionService`, `ContentCheckFieldLocator`.

### Happy path

AC1 — Saved value uses stored results
  Given a page whose saved Search description is empty and a stored failing "Add a search description" result
  When problems are found for that field with a value equal to the saved one
  Then the problems are the stored failing results for that field

AC2 — Saved value runs no checks
  Given the same page and stored results
  When problems are found with a value equal to the saved one
  Then no check runs

AC3 — Changed value is checked fresh
  Given a page whose saved page title is 40 characters and passes
  When problems are found with an unsaved 85-character title
  Then the problems include "Shorten the page title to 60 characters"

AC4 — Only this field's checks count
  Given a page with failing checks on Search description and on Page title
  When problems are found for Search description
  Then only problems whose targets name Search description, its culture and segment are returned

AC5 — Field in a nested block
  Given an FAQ item two blocks deep whose answer is empty, with a failing required check from the FAQ item's policy
  When problems are found for that answer by its path
  Then "Add an answer" is returned

AC6 — Page-level topic check reaching into a block
  Given a page-level placeholder-text check whose criterion targets a block field
  When problems are found for that block field
  Then that criterion's problem is returned

AC7 — Problems come in requirement order
  Given open problems at Optional, Mandatory and Recommended
  When problems are found
  Then they are ordered Mandatory, Recommended, Optional

### Sad path

AC8 — Nothing to fix
  Given a field with no open problems
  When a suggestion is asked for
  Then the outcome is `NothingToFix` and the writer is not called

---

## SF2: Re-check a value without side effects

As a backoffice editor,
I want a suggested value checked before I see it, without anything being saved or announced,
so that I only see values that pass and nothing else changes on the site.

Spec: R6, R8, R10, R12. Where: `ContentCheckResolutionService` override, `ContentCheckRunner`
`IsTrial`, `ContentCheckValueOverride`.

### Happy path

AC1 — A top-level value passes
  Given Search description is empty and "Add a search description" fails
  When the field is re-checked with a 136-character value
  Then that check passes

AC2 — A nested block value passes
  Given an FAQ answer two blocks deep is empty
  When the page is re-checked with a top-level Content Rows value that holds a new answer
  Then the FAQ item's required-answer check passes for that block

AC3 — Pass and NotApplicable both count as passing
  Given a check that returns NotApplicable for the new value
  When the value is re-checked
  Then that check counts as passing

### Sad path

AC4 — Over the data type's limit
  Given a Textbox whose data type has a `maxLength` of 60
  When a 61-character value is re-checked
  Then the value counts as failing

AC5 — A rich text value that drops a block
  Given a rich text field holding one embedded block
  When a value without that block is re-checked
  Then the value counts as failing

AC6 — No stored results
  Given any re-check
  When it finishes
  Then the stored results for the page are unchanged

AC7 — No result cache
  Given a value that was re-checked once
  When the same field is re-checked with a different value
  Then the check runs again instead of returning the first verdict

AC8 — No report notification
  Given any re-check
  When it finishes
  Then `ContentCheckReportCompletedNotification` is not published

AC9 — Page-HTML checks are left out
  Given an image alt text problem on the field
  When the field is re-checked
  Then that problem is listed as not re-checked instead of being run

---

## SF3: Suggest a value that passes

As a backoffice editor,
I want one suggestion per field that fixes as much as it can without breaking anything,
so that I can trust a suggestion enough to apply it.

Spec: R5, R7, R9, Targets. Where: `ContentCheckSuggestionService`.

### Happy path

AC1 — First try passes
  Given a field with one open problem and a writer whose first value fixes it
  When a suggestion is asked for
  Then the outcome is `Suggested` with that value

AC2 — Fixed problems are listed
  Given a first value that fixes "Add a search description"
  When a suggestion is asked for
  Then `fixed` holds "Add a search description"

AC3 — Partly fixed is still a suggestion
  Given two open problems and a value that fixes one and breaks nothing
  When a suggestion is asked for
  Then the outcome is `Suggested` with the other problem in `stillOpen`

AC4 — Second try after a failed first
  Given a first value that fixes nothing and a second value that fixes the problem
  When a suggestion is asked for
  Then the outcome is `Suggested` with the second value

AC5 — The second try is told what's still failing
  Given a first value that fails
  When the writer is called again
  Then its request holds the problems still open after the first try

AC6 — Earlier suggestions are passed on
  Given `earlierSuggestions` holding one earlier value
  When the writer is called
  Then its request holds that value as one not to repeat

AC7 — `basedOn` is the field's value now
  Given a request with an unsaved field value
  When a suggestion is returned
  Then `basedOn` is that unsaved value

### Sad path

AC8 — Breaks a passing check
  Given two tries whose values each fix the problem but fail a check that passed before
  When a suggestion is asked for
  Then the outcome is `NoPassingValue`

AC9 — No more than 2 tries
  Given a writer whose values never pass
  When a suggestion is asked for
  Then the writer is called exactly 2 times

---

## SF4: Write a value with AI

As a site admin who has set up Umbraco.AI,
I want suggestions written by the chat profile I choose, or the default one,
so that I control which model and settings write content.

Spec: Settings, R11, R14, R16. Where: `AIContentCheckSuggestionWriter`,
`SuggestionPromptBuilder`, `ContentChecksSuggestionOptions`.

### Happy path

AC1 — The configured profile is used
  Given `ContentChecks:Suggestions:Profile` is "content-suggestions", a chat profile
  When a value is written
  Then the chat call uses the "content-suggestions" profile

AC2 — Falls back to the default chat profile
  Given no `Profile` setting
  When a value is written
  Then the chat call is made without a profile, so Umbraco.AI's default chat profile is used

AC3 — The call has its own feature alias
  Given any write
  When the chat call is made
  Then it uses the alias `content-check-suggest-fix`

AC4 — The reply is read as a structured value
  Given a reply of `{ "value": "Plan, run and measure…", "declined": false }`
  When the write finishes
  Then the result value is "Plan, run and measure…"

AC5 — Rich text keeps its blocks
  Given a rich text field with one embedded block and a reply of plain HTML
  When the write finishes
  Then the result is `{ markup, blocks }` with that block kept

AC6 — The prompt stays within 4,000 characters of page text
  Given a page whose other text fields hold 20,000 characters
  When the prompt is built
  Then the page text in it is at most 4,000 characters

AC7 — The model may decline
  Given a reply of `{ "declined": true, "reason": "who said the quote" }`
  When the write finishes
  Then the outcome is `Declined` with reason "who said the quote"

AC8 — Placing a value in a nested block
  Given a top-level Content Rows value and a path to an FAQ answer
  When the value is placed
  Then the returned top-level value holds the new answer in that block

### Sad path

AC9 — A profile that isn't a chat profile turns suggestions off
  Given `Profile` names a profile whose capability is Decision
  When suggestions are checked for availability
  Then they are off

AC10 — A wrong profile is logged
  Given `Profile` names a profile whose capability is Decision
  When suggestions are checked for availability
  Then a warning naming the profile is logged

AC11 — Provider errors keep their category
  Given the provider throws `AIProviderException` with category `RateLimited`
  When a value is written
  Then the failure carries category `RateLimited`

---

## SF5: Ask for a suggestion over the API

As a backoffice editor's browser,
I want one endpoint that returns a checked suggestion for a field,
so that the Checks tab can show it.

Spec: Endpoints, R13, R14, R15, R16. Where: `SuggestFixController`,
`ContentCheckSuggestionRateLimiter`.

### Happy path

AC1 — A suggestion comes back
  Given an editor with Update on the page and a field with an open problem
  When they POST to `suggestion`
  Then the response is 200 with status `Suggested`

### Sad path

AC2 — No Update permission
  Given an editor with Browse but not Update on the page
  When they POST to `suggestion`
  Then the response is 403

AC3 — Unknown field
  Given a path to a block that isn't in `rootValue`
  When they POST to `suggestion`
  Then the response is 404

AC4 — Unsupported editor
  Given a field whose editor is a content picker
  When they POST to `suggestion`
  Then the response is 400

AC5 — No writer or no profile
  Given no chat profile is found
  When they POST to `suggestion`
  Then the response is 409

AC6 — The 11th request in a minute
  Given an editor who made 10 requests in the last minute
  When they POST an 11th
  Then the response is 429 with a `Retry-After` header

AC7 — A provider failure
  Given the writer fails with category `Transient`
  When they POST to `suggestion`
  Then the response is 502 with category `Transient`

AC8 — Authentication errors are logged
  Given the writer fails with category `Authentication`
  When they POST to `suggestion`
  Then the error's details are logged

AC9 — Gives up after 60 seconds
  Given a writer that hasn't answered after 60 seconds
  When they POST to `suggestion`
  Then the response is 502 with category `Transient`

---

## SF6: Know which places can be suggested

As the Checks tab,
I want each place in the summary to say whether a suggestion is possible,
so that I only show a Suggest button where it can work.

Spec: R1, the changed `check-summary` endpoint. Where: `ContentCheckSummaryBuilder`,
`CheckSummaryPlace`.

### Happy path

AC1 — A text field can be suggested
  Given a writer, a chat profile, and a failing Textbox place
  When the summary is built
  Then that place has `canSuggest` true

AC2 — A rich text field can be suggested
  Given a writer, a chat profile, and a failing Rich Text place
  When the summary is built
  Then that place has `canSuggest` true

AC3 — Segment is passed through
  Given a place on segment "vip"
  When the summary is built
  Then that place has `segment` "vip"

### Sad path

AC4 — No writer registered
  Given the AI project isn't installed
  When the summary is built
  Then every place has `canSuggest` false

AC5 — Unsupported editor
  Given a failing place on a content picker
  When the summary is built
  Then that place has `canSuggest` false

AC6 — Whole-page results
  Given a whole-page result
  When the summary is built
  Then it has no place with `canSuggest` true

---

## SF7: See a Suggest button on a failing field

As a backoffice editor on the Checks tab,
I want a Suggest a fix button on each failing field AI can help with,
so that I can ask for a fix right where I see the problem.

Spec: Checks tab: Suggest buttons. Mockup: `mockups/checks-suggest.png`.

### Happy path

AC1 — One-place row
  Given a one-place row whose place has `canSuggest` true
  When the Checks tab shows
  Then the row has a Suggest a fix button

AC2 — Merged row
  Given an expanded merged row with 2 places that both have `canSuggest` true
  When the Checks tab shows
  Then each place has its own Suggest a fix button

### Sad path

AC3 — Not suggestable
  Given a place with `canSuggest` false
  When the Checks tab shows
  Then it has no Suggest a fix button

---

## SF8: Read a suggestion in a modal

As a backoffice editor,
I want to see the current value, the suggestion and what it fixes side by side,
so that I can judge it before I apply it.

Spec: Suggest a fix modal, other states. Mockups: `mockups/checks-suggest-modal.png`,
`mockups/checks-suggest-states.png`.

### Happy path

AC1 — Opening sends the request
  Given a Suggest a fix button
  When the editor clicks it
  Then a request is sent with the open page's top-level value

AC2 — Waiting text
  Given a request in flight
  When the modal shows
  Then Suggested reads "Writing a suggestion"

AC3 — Apply waits
  Given a request in flight
  When the modal shows
  Then Apply is disabled

AC4 — A suggestion is shown
  Given a `Suggested` response
  When the modal shows it
  Then Current, Suggested and Checked hold the response's values

AC5 — Apply is ready
  Given a `Suggested` response
  When the modal shows it
  Then Apply is enabled

AC6 — The heading says where the field is
  Given an FAQ answer two blocks deep
  When the modal opens
  Then the box heading reads "Content › Content Rows › FAQ: Pricing questions › Can I cancel any time? › Answer"

AC7 — Unsaved value
  Given the field's value in the open page differs from the saved one
  When the modal shows
  Then the label reads "Current (not saved yet)"

AC8 — Try another
  Given a shown suggestion
  When the editor clicks Try another
  Then a new request is sent with that suggestion in `earlierSuggestions`

AC9 — Rich text is sanitised
  Given a rich text suggestion containing a `<script>` tag
  When the modal shows it
  Then the script is not in the page

AC10 — The AI notice shows with a suggestion
  Given a `Suggested` response
  When the modal shows
  Then the `uai-disclosure-notice` is shown

### Sad path

AC11 — Declined
  Given a `Declined` response with reason "who said the quote"
  When the modal shows
  Then Suggested reads "No suggestion. This needs facts only you know: who said the quote."

AC12 — Provider failure text
  Given a 502 response
  When the modal shows
  Then Suggested reads "Couldn't write a suggestion"

AC13 — Provider failure can be retried
  Given a 502 response
  When the modal shows
  Then a Try again button shows

AC14 — Rate limit
  Given a 429 response with `Retry-After: 40`
  When the modal shows
  Then Suggested reads "You've asked for 10 suggestions in the last minute. Try again in 40 seconds."

AC15 — Close cancels
  Given a request in flight
  When the editor clicks Close
  Then the request is cancelled

---

## SF9: Apply and undo a suggestion

As a backoffice editor,
I want to put a suggestion into the open page with one click, and take it back,
so that I fix the field quickly and still decide what gets saved.

Spec: Suggest a fix modal (Apply), Replace your changes?, Checks tab: Suggest buttons
(Applied, Undo). Mockups: `mockups/checks-suggest.png`, `mockups/checks-suggest-confirm.png`.

### Happy path

AC1 — Apply a top-level value
  Given a suggestion for Search description
  When the editor clicks Apply
  Then the open page's Search description holds the suggested value

AC2 — Apply a nested value
  Given a suggestion for an FAQ answer two blocks deep
  When the editor clicks Apply
  Then that FAQ item's answer in the open page holds the suggested value

AC3 — Other unsaved edits survive
  Given an unsaved edit to another FAQ item in the same Content Rows
  When a suggestion for this FAQ answer is applied
  Then the other FAQ item keeps its unsaved edit

AC4 — Nothing is saved
  Given an applied suggestion
  When Apply finishes
  Then the saved page is unchanged

AC5 — The row shows Applied
  Given an applied suggestion
  When the modal closes
  Then the place's second line reads "Applied. Save the page to keep it."

AC6 — Undo takes the button's place
  Given an applied suggestion
  When the modal closes
  Then an Undo button shows where Suggest a fix was

AC7 — Undo
  Given an applied suggestion
  When the editor clicks Undo
  Then the field holds its value from before Apply

### Sad path

AC8 — The field changed after the suggestion
  Given the field's value in the open page no longer equals `basedOn`
  When the editor clicks Apply
  Then the "Replace your changes?" confirm opens

AC9 — Cancel keeps the editor's value
  Given the "Replace your changes?" confirm
  When the editor clicks Cancel
  Then the field keeps the editor's value

AC10 — The adapter refuses
  Given a field the editor can't edit in this language
  When the editor clicks Apply
  Then the modal stays open with the adapter's message under Suggested
