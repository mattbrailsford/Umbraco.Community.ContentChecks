---
name: markup-attribution-decision
description: Rendered-page findings are traced back to editor fields; own-host absolute addresses count; template findings are dropped; double block reports are kept
type: decision
---

- Markup checks fetch the rendered page, then trace each finding back to where it came from:
  - Field: attributed to the editor's field (with its block path).
  - Other page: kept, but capped at Warn.
  - Template: dropped and logged, since an editor can't fix it.
- Images and links are matched by address in relative form. An absolute or protocol-relative
  address whose host is one of the site's own (the page root's Umbraco domains plus the fetched
  URL's host) is turned into its relative form first. Other hosts stay external.
- A page run reads nested blocks; a block's own policy also reads that block. A field in a block
  can therefore show up twice, once per policy. Kept on purpose: it's rare (PR #6 choice 4).
- A cascaded block reads only its own fields.
- Each issue carries a short plain-text quote of the item (heading text, link text and target,
  image file name, placeholder words), built server-side from the parsed page, never raw HTML.

**Why:** ootb-checks-wave-1 needed editors to see only what they can fix, on the field they fix
it in; the user decided choices 4 and 5 on PR #6.
**How to apply:** a new markup check reports page elements and lets attribution sort them; don't
attribute by hand in the check.
