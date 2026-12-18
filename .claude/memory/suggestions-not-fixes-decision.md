---
name: suggestions-not-fixes-decision
description: checks stay read-only; suggest-a-fix writes a value only into the open page, the editor saves
type: decision
---

Checks never change content. The suggest-a-fix feature (18-12-2026) keeps this: a suggestion
is written by a separate writer, re-checked in memory, and applied only to the open page in
the backoffice. Saving stays the editor's action, through the normal editing pipeline.

Trial re-checks never store results, never use the result cache, and never publish
`ContentCheckReportCompletedNotification` (the run request's internal `IsTrial` flag).

**Why:** a content edit needs versioning, permissions and publish validation, which a check
must not own. A trial value seen as a real report would mislead Automate and other listeners.
**How to apply:** never add a "fix" method to a check contract, and never save content from
the package. Any new path that runs checks on a value that isn't saved sets `IsTrial` and
gives the snapshot a null `ContentStamp`.
