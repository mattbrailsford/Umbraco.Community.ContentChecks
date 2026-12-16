---
name: content-stamp-rule-version-decision
description: Stored content stamps carry a rule-version prefix ("v2:"); bump it to make old results read stale and re-evaluate
type: decision
---

`ContentCheckSnapshot.RuleVersion` (`"v2:"`) prefixes every stored content stamp. A stored result
whose stamp doesn't match the current one reads as stale, so the page re-evaluates. Old rows are
not rewritten and there is no migration.

**Why:** checks-results-redesign changed how culture and segment are narrowed by property
variance. Results stored under the old rules could hold wrong Fails that would otherwise last
until the page was edited.
**How to apply:** when a change to checks, snapshots or resolution means stored results may now
be wrong, bump the prefix (`v3:`, ...) instead of writing a data migration.
