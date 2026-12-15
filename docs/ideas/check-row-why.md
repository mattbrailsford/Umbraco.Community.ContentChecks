# Why a check row asks for something

Rows on the document Checks tab say what to do ("Add a meta description"), but not why it
matters. Without a reason they can read as blunt orders. Seen on the demo during
checks-results-redesign, 15-12-2026.

## The idea

Give each row a short reason, such as "Search engines show it under your page title."

- Each check type comes with a sensible default reason.
- The admin can rewrite it per check in the policy, the same way rubric checks already have
  "Instruction for editors".

## Why it needs more thought

A reason helps the first few times. Once an editor knows it, it's noise on every row, every
day. Whatever we build has to fade out of the way. Some directions to explore:

- Show the reason once per editor per check, or until they've fixed that check a few times.
- Keep it behind a small "Why?" toggle, like the "What's checked" toggle.
- Show it only on rows the editor hasn't seen before, or only in the expanded row.
- Let the editor dismiss reasons for good.

## Not this

- AI-written reasons. They cost money every run, vary between runs, and can be wrong.
- Softer wording on its own. Most of the bluntness came from rows not naming the thing.
  checks-results-redesign's T16d fixes that part.
