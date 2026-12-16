---
name: check-permissions-decision
description: Starting a check needs Update on the page, viewing results needs Browse; several-page runs also need Content Checks section access
type: decision
---

- **Start a check** (Checks view, `POST /evaluation`, `run_content_checks` agent tool) on one
  page: Update permission on that page. No section access needed.
- **Start a run over several pages:** Update on every page **plus** Content Checks section access.
- **View results** (`GET /check-summary/{contentKey}`): Browse permission on the page. Section
  access alone is not enough (no Browse gives 403).
- **Watch a run** (run hub, `GET /evaluation/{runId}`): section access, or Browse/Update on the
  one page the run is for.
- Browse-only users see saved results but can't start a check; the summary's `canRun` tells the UI.
- Authorize first, then 404 for an unknown key (the CMS content permission check lets unknown
  keys through).
- Admin-only bits (Show details table, `list_content_check_policies`) stay behind Content Checks
  section access. `run_content_checks` uses Umbraco.AI's `IUmbracoWriteAuthorizer` (Update).

**Why:** user decision (checks-results-redesign). Editors without the Content Checks section
must be able to see and re-run checks on pages they edit; starting a check writes results, so it
needs Update, not just Browse.
**How to apply:** any new endpoint, hub method or agent tool that starts or reads checks for a
page follows these rules. A derived controller can't drop a base `[Authorize]`, so a page-level
endpoint needs a controller base without the section policy.
