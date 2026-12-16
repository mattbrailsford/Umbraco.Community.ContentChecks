---
name: openapi-duplicate-403-gotcha
description: Don't declare ProducesResponseType 403 on an authorized Management API action; a duplicate 500s the whole OpenAPI document
type: gotcha
---

Don't put `[ProducesResponseType(StatusCodes.Status403Forbidden)]` on a Management API action
whose controller injects `IAuthorizationService` (or is otherwise authorized). The CMS's
`BackOfficeSecurityRequirementsTransformer` adds the 403 itself; a second one throws
"An item with the same key has already been added. Key: 403" and the whole
`/umbraco/openapi/content-checks-management.json` answers 500, so `generate-client` fails.

**Why:** T10 added the attribute to `StartEvaluationController`; it only surfaced when T11 ran
`generate-client`. Nothing at build time catches it.
**How to apply:** return `Forbid()` without declaring 403. `OpenApiDocumentTests` requests the
document and fails if it 500s.
