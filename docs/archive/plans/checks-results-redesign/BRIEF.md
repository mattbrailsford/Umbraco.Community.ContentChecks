# Brief: Checks results redesign

The Checks tab on a document lists every check, grouped by policy and document type. With nested blocks it gets very long, and editors can't tell what to fix first or where it is.

> [!IMPORTANT]
> **2 guesses need your OK.** This brief was written from the design conversation on 13-11-2026, not from a separate interview.
>
> 1. The main audience is content editors with no access to the Content Checks section. Admins get extras, but the screen is built for editors.\
>    *If not:* the screen can stay behind section access, and the auth change in the design goes away.
> 2. Success is judged by eye on the demo Home page (19 blocks, nested FAQ), not by a measured target.\
>    *If not:* we add a target, such as "an editor finds and opens the first failing field in under 10 seconds".

## Why now
- More checks, especially on nested blocks, make the current list too long to use.
- Editors need to act on results, not read a report.

## Done when
- An editor opens Checks and sees, at the top, how many things they must fix before publishing.
- Each failure says what to do in plain words, and where.
- The same problem across many blocks shows as one line, not many, and expands to list them.
- Passing, never-checked, changed-since and no-checks pages all look like the same screen.
- Admins can still see the technical detail.

## Must work with
- Umbraco 18 (`[18.3.1, 18.999.999)`).
- Block List and Block Grid, nested to any depth.
- Invariant and culture-variant documents.

## Unknowns
- Whether block labels can be rendered the way the block editor shows them.
- How markup checks (alt text, H1) can point to the block an image came from.

## Not doing
- **A Fix button that opens the field.** It waits for the "suggest a fix" feature, so we design it once, for that.
- **Marks inside the editor itself (on fields and blocks).** Needs CMS changes; tab badges are as far as we go.
- **Changes to how checks run or are stored.** This is a presentation change.
