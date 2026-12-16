---
name: workspace-context-ctor-gotcha
description: Umbraco builds workspace-context classes with extra constructor arguments; don't give one a constructor shape of your own
type: gotcha
---

Umbraco's backoffice builds a `workspaceContext` extension's class itself, and passes it more
constructor arguments than just the host. A workspace context that adds its own constructor
parameters (for example, to inject a fake for tests) breaks when the real backoffice builds it,
even though its component tests pass.

**Why:** T15's first build did this in `document-checks`; only the demo-site smoke caught it, not
the unit tests.
**How to apply:** keep the constructor the shape Umbraco calls. For tests, put the parts you want
to fake behind protected factory methods (seams) that a test subclass overrides.
