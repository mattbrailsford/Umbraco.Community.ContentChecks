---
name: agent-tool-cultures-decision
description: run_content_checks checks every culture when none is given, adds otherCulturesWithMustFix when one is, and counts block and whole-page results per culture
type: decision
---

On a culture-varying page, `run_content_checks`:

- **No culture given:** evaluates every available culture and merges them. Entries keep their
  `culture`, counts are summed, `publishBlocked` is judged across all cultures (true if a guard
  would block any).
- **A culture given:** reports that culture alone, plus `otherCulturesWithMustFix`
  (`[{ culture, mustFixCount }]`, empty when none) from one extra evaluation per other culture.
  It counts only each culture's own results, not shared ones.
- **Shared vs per culture:** a result is counted once (from the first culture's pass, reported
  with no culture) only when it has no block path and every target is a top-level invariant
  page property. Whole-page and nested block results count per culture, since that content can
  differ by culture.
- It evaluates fresh and never reads stored results, so it matches the content now. Cost: N
  evaluations for N cultures.
- Invariant pages and segments behave as before.

**Why:** user decision (checks-results-redesign). An agent fixing one culture must not report
"ready" while another culture still has must-fix problems.
**How to apply:** keep this shape when changing the tool, its description or its result records
(all internal).
