# Brief: Suggest a fix

Editors see what's wrong on the Checks tab but have to work out and type every fix
themselves. This feature lets AI suggest a new value for a failing text or rich text field, on
the page or inside a block, which the editor can apply to the open page and then save.

## What a suggestion does
- It is offered for any failing result that names one field, whatever kind of check failed
  (rule, rubric, or a page-HTML check traced back to a field).
- It is shown when it fixes at least one problem on the field and breaks no check that was
  passing. The editor is told which problems are still left.
- For rich text, it keeps what's in the field that isn't text: links, images and blocks
  placed in the text stay where they are. The AI only rewrites words and simple formatting
  (bold, lists, headings).
- Apply never replaces unsaved edits to that field without warning the editor first.
- It is written by an AI profile the admin picks, separate from the one that judges. No
  profile picked means no Suggest button.
- Each user can ask for at most 10 suggestions a minute.

## Why now
- The CTO is comparing Content Checks with ProWorks Page Evaluator, and likes that ProWorks
  editors can apply AI-written fixes. This is the biggest gap on our side. See the
  [comparison doc](https://claude.ai/artifact/VZPX1TJWjqHMJ71aB3UBnx).
- Closing that gap feeds the decision on whether Content Checks becomes officially supported.
- The results redesign is done. It dropped its Fix button on 14-12-2026 and left "how an
  editor reaches the field" to this feature.

## Done when
- On the demo site, an editor fixes a failing top-level field (such as a meta description
  that's too long) without typing: Suggest, Apply, Save.
- The same works for a field inside a nested block (such as an empty FAQ answer on the Home
  page).
- A field with several failing checks gets one suggestion that takes all of them into
  account, must-fix problems first.
- A merged row covering several places (such as "Add an answer" on five FAQ blocks) offers
  one suggestion per place.
- The same works for a rich text field, and the suggestion keeps the field's links and images.
- Nothing is saved until the editor clicks Save.
- Every suggestion has been re-checked against that field's checks before the editor sees it.

## Must work with
- Umbraco CMS 18 (`v18/dev`), .NET 10. Umbraco 17 can follow later as a backport.
- Umbraco.AI 18.9 or later, already a dependency of the AI project.
- SQL Server and SQLite.
- Field types: Textbox, Textarea and Rich Text (the Tiptap editor). Markdown and Tags wait.
- Pages in more than one language: each language's field is a separate field with its own
  suggestion.

## Unknowns
- **Applying a value inside a block from the Checks tab.** Never tried. The earlier Fix spike
  opened a block's editor by URL, but writing a value into a block in the open page is a
  different problem. Block Grid, fields on a non-first tab, and multi-language pages were
  never tested either.
- **Re-checking costs.** Re-checking against a rubric is a second paid AI call per
  suggestion. Page-HTML checks render the saved page, so they may not be able to re-check an
  unsaved value at all.
- **The open page may not match the results.** Results are for the last saved version. If
  the editor has changed the field since, the suggestion may be based on an old value.
- **What Umbraco.AI offers for writing a value.** The rubric check uses its Decision API,
  which only returns a yes/no score. Writing text needs a different call. Check what 18.9+
  provides, and whether it can be asked for a reply in a fixed shape.
- **Rich text values.** A rich text field stores HTML, and can hold blocks inside the text.
  The suggestion has to be safe HTML, and must not break or drop those blocks. How the AI is
  told what it may and may not change is not yet known.
- **Showing a rich text change.** Old value beside new is easy for plain text. For rich text
  the editor needs to see what changed without reading raw HTML.
- **Field limits.** The AI should know the field's own limits (such as a max length set on the
  data type). Where these come from is not yet known.

## Not doing
- **Fields other than text and rich text.** Pickers, media, and block lists as a whole are
  left out. The value shapes are too varied for a first version.
- **Results about the whole page.** These include page-wide rubric results and checks like
  "page has one H1". There's no single field to put a value in.
- **Agents.** They already fix results by passing the field to Umbraco.AI's edit tools.
  This feature is for editors on the Checks tab.
- **Saving for the editor.** Apply only changes the open page. This keeps to the existing rule
  that checks never change content themselves.
