---
name: results-per-culture-decision
description: Variant pages are evaluated and stored per culture; reads narrow culture/segment by property variance; deleting a language clears its results
type: decision
---

- A culture-varying page is evaluated once per available culture, and results are stored per
  culture. A culture-varying page with no available cultures is checked in the default language.
- Reads (snapshots, summary, publish gate) narrow the requested culture and segment by each
  property's variance: an invariant property is read with no culture, a variant one with it.
  Nested block values with a null culture on a culture-variant property use the default language.
- Deleting a language clears its stored results (internal `IContentCheckResultMaintenance`, so
  the public `IContentCheckResultService` is unchanged).
- Run progress across cultures compares done/total fractions, not raw counts.

**Why:** checks-results-redesign found results read with the wrong culture for invariant
properties (wrong Fails) and one stored result set for a page with several cultures.
**How to apply:** new checks and new readers of results go through the resolution service and
narrowed snapshots; never read values by the run's culture directly. Changing these rules in a
way that makes stored results wrong needs a content stamp bump (see
content-stamp-rule-version-decision).
