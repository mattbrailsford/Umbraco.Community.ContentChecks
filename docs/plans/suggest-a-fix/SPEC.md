# Spec: Suggest a fix

## Endpoints

Base path: `/umbraco/content-checks/management/api/v1`

**`POST suggestion`** one field's value now, and earlier suggestions to avoid repeating

```ts
{
  contentKey: string;
  culture: string | null;
  segment: string | null;
  propertyAlias: string;                                  // the field itself
  path: { propertyAlias: string; elementKey: string }[]; // blocks from the page down, [] on the page
  rootValue: unknown;                                     // the open page's value of the top-level field
                                                          // (path[0]'s property, or the field itself)
  earlierSuggestions: string[];                           // display values already shown, for Try another
}
```

- **200** a suggestion outcome:

  ```ts
  {
    status: "Suggested" | "Declined" | "NoPassingValue" | "NothingToFix" | "NotReCheckable";
    value: unknown | null;           // the field's new value, set for Suggested
    basedOn: unknown | null;         // the field's value the suggestion was written from
    displayValue: string | null;     // plain text, or HTML for rich text
    fixed: string[];                 // instructions this value fixes
    stillOpen: string[];             // instructions it doesn't
    notReChecked: string[];          // page-HTML problems, checked after Save
    reason: string | null;           // Declined: what the AI needs to know
  }
  ```
- **400** the field isn't Textbox, Textarea or Rich Text, or the request is over a limit:
  `rootValue` over 512 KB, more than 5 `earlierSuggestions`, or one over 20,000 characters
- **403** no Update permission on the page
- **404** no such page, block or field (a path that doesn't match the page or `rootValue` too)
- **409** no suggestion writer, or no chat profile found
- **429** rate limit; `Retry-After` header in seconds
- **502** the AI provider failed; problem details carry a category (`Transient`,
  `RateLimited`, `Authentication`, `Blocked`, `Unknown`)

**`GET check-summary/{contentKey}`** (changed) each place also carries
`canSuggest: boolean` and `segment: string | null`.

## Settings

```json
{
  "ContentChecks": {
    "Suggestions": {
      "Profile": "content-suggestions"
    }
  }
}
```

`Profile` is an Umbraco.AI chat profile alias. Empty or missing means Umbraco.AI's default
chat profile. A `Profile` alias that doesn't exist, or isn't a chat profile, logs a warning
and turns suggestions off; it doesn't fall back.

## Rules

- **R1** `canSuggest` is true only when a writer is registered, a chat profile is found (the
  setting's, else Umbraco.AI's default), the place
  names one field, and that field's editor is `Umbraco.TextBox`, `Umbraco.TextArea` or
  `Umbraco.RichText`. Whole-page results never have it.
- **R2** The open problems come from the stored results when the sent value equals the saved
  one, and from running the field's checks on the sent value otherwise.
- **R3** The checks for a field are those whose result targets name that field, culture and
  segment, on the field's own page or block, plus page-level topic checks whose criteria
  target it.
- **R4** No open problems gives `NothingToFix`, with no AI call.
- **R4b** A field whose only open problems are page-HTML ones gives `NotReCheckable`, with no AI call (the AI keeps links and images as they are, so it cannot fix them). `canSuggest` should be false for such a place; if it is true the modal shows "Checked after you save: ..." with Close only. Mixed fields still get a suggestion, with the page-HTML problems in `notReChecked`.
- **R5** The AI gets the problems in this order: Mandatory, then Recommended, then Optional.
- **R6** A value counts as passing a check when the re-check gives Pass or NotApplicable for
  every target on that field.
- **R7** `Suggested` needs at least one problem fixed and no check that passed before now
  failing. Otherwise the writer gets one more try with what's still failing. If that fails
  too, the result is `NoPassingValue`.
- **R8** A Textbox or Textarea value over the data type's `maxLength` counts as failing.
- **R9** `earlierSuggestions` are sent to the AI as values not to repeat.
- **R10** A rich text suggestion keeps every link, image and block in the field. A value that
  drops a block is treated as failing.
- **R11** The AI never invents names, numbers, dates, prices or quotes. When the fix needs one,
  it declines and says what's missing.
- **R12** Re-checks never store results, never use the result cache, and never publish
  `ContentCheckReportCompletedNotification`.
- **R13** Each user can make 10 requests a minute on each server. The 11th gets 429.
- **R14** `Authentication` and `Unknown` provider errors are logged with details. The editor
  sees only the plain message.
- **R15** Requests need Update on the page, the same as starting a check.
- **R16** A request gives up after 60 seconds and returns 502 with category `Transient`.
- **R17** When the AI's reply can't be read as a suggestion, the writer asks once more before
  giving up with 502.
- **R18** A problem from a check that states what it requires (an AI rubric's rubric) is sent
  to the AI with that text, so the AI can judge what to write.

## Checks tab: Suggest buttons

Each row or place that names one text or rich text field gets a **Suggest a fix** button.

![Checks tab with Suggest buttons mockup](./mockups/checks-suggest.png)

[Mockup source](./mockups/checks-suggest.html)

- A one-place row has the button on the row. A merged row has it on each place, once
  expanded.
- After Apply, the row's or place's second line becomes "Applied. Save the page to keep it."
  in the positive colour, and an Undo button takes the Suggest button's place. The row keeps
  its usual height and spacing. This lasts until the editor saves the page, leaves it, or runs the
  checks again; it is not marked fixed.
- The failure count above the rows stays as it is, because it describes the saved page. Beside
  it a pending note reads "N applied, save to keep" (N counts places, not rows), in the
  positive colour. It follows the Applied state exactly: Undo lowers it, and a save, leaving the
  page or a new run clears it. The Checks tab badge is left alone.
- Undo puts the old value back. It works until the editor saves, leaves the page, or runs the
  checks again; then the Undo button goes away.
- Readers without Update on the page don't see the button.

## Suggest a fix modal

A medium sidebar modal, opened from a Suggest a fix button.

![Suggest a fix modal mockup](./mockups/checks-suggest-modal.png)

[Mockup source](./mockups/checks-suggest-modal.html)

| When | The modal |
|---|---|
| Opens | Sends the request at once; Suggested shows "Writing a suggestion", Apply disabled |
| `Suggested` | Suggested and Checked filled in; Try another and Apply enabled |
| Apply | Places and stages the value, closes, and the row shows Applied |
| Try another | A new request, with this value in `earlierSuggestions` |
| Close | Nothing changes; an open request is cancelled |

- The modal reads the top-level field's value from the open page when it opens.
- The box heading is where the field is: the row's `where` names, then the place's block
  names, ending with the field's name. For example "SEO › Search description", or "Content ›
  Content Rows › FAQ: Pricing questions › Can I cancel any time? › Answer".
- To fix lists the open problems the server found, in requirement order, with the Checks
  tab's level dots.
- "Current" reads "Current (not saved yet)" when the open page's value for that field differs from the
  saved one. Compare that one value; `getHasUnpersistedChanges()` can already be true on a
  fresh load, so it can't tell.
- Apply reads the top-level field fresh. If the target field's value no longer equals
  `basedOn`, it asks before replacing (below). Changes elsewhere in the same block list
  don't count and are kept.
- Apply places `value` in the fresh top-level value through Umbraco.AI's property value
  endpoint, then stages it with `UaiDocumentAdapter.applyValueChange`. The page is marked as
  changed, so the "discard changes" prompt works as usual.
- If the adapter refuses (the editor can't edit that field or language), the modal shows its
  message under Suggested and stays open.
- Opened with `umbOpenModal`, with no URL of its own: it edits nothing saved and has nothing
  to come back to.
- The AI notice uses Umbraco.AI's `uai-disclosure-notice`, so it follows the site's
  disclosure setting. It shows only when there is a suggestion.
- Rich text values are shown through `sanitizeHTML` from `@umbraco-cms/backoffice`.
- Rich text is shown rendered on both sides, with no marks on the words that changed.

## Suggest a fix modal: other states

![Suggest a fix states mockup](./mockups/checks-suggest-states.png)

[Mockup source](./mockups/checks-suggest-states.html)

| When | Suggested shows | Buttons |
|---|---|---|
| `Declined` | "No suggestion. This needs facts only you know: …" (the AI's reason, with one closing full stop) | Close |
| `NoPassingValue` | "Couldn't find a value that passes" | Close, Try again |
| `NothingToFix` | "This looks fixed already. Save and check again." | Close |
| 502 | "Couldn't write a suggestion", the category's message | Close, Try again |
| 429 | "You've asked for 10 suggestions in the last minute. Try again in N seconds." | Close |
| 409, 400, 404 | "Suggestions aren't available for this field." | Close |

- `stillOpen` items show in the warning colour under the fixes in Checked.
- `notReChecked` items show as an info line in Checked: "Checked after you save: …". When a
  field varies by language and no language was sent, nothing waits for Save, so the modal says
  that instead: "This field is different in each language, and no language was given to check a
  suggestion in. Open the page in a language and try again."
- The tab, field and block names in the modal and rows are the content type's own names, from the
  summary (`tabName`, `fieldName`, path step `propertyName`).

## Replace your changes?

Shown on Apply when the field changed after the suggestion was written.

![Replace your changes mockup](./mockups/checks-suggest-confirm.png)

[Mockup source](./mockups/checks-suggest-confirm.html)

- Replace applies; Cancel leaves the field and keeps the modal open.
- Uses the CMS's own confirm modal (`umbConfirmModal`), not a new one.
- The field's name is in bold in the message.
- Undo asks the same question when the field changed after Apply: "You changed **Search
  description** after this suggestion was applied. Undoing it replaces what you typed." Replace
  puts the old value back; Cancel leaves the field and keeps the Undo button.

## Targets

- No extra AI calls: a request makes at most 2 writer calls, plus 1 per failing rubric for
  each re-check.
- The Checks tab doesn't load or call anything new until a Suggest button is clicked.
- Every new control can be reached and used with the keyboard. Every new string is
  localized.
