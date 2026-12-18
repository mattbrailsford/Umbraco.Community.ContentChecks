---
name: topics-and-criteria-decision
description: Standard checks are topics that collect items, judged by discovered criteria; criteria config keys, visibleWhen, and the all-NotEvaluated rule
type: decision
---

- A standard check is a topic (`TopicContentCheckBase`, with property and markup variants). The
  topic collects items (images, headings, links, fields); criteria judge them.
- Criteria are discovered by `[ContentCheckCriterion(topicAlias, alias, name, ...)]`. List-style
  criteria share `ContentCheckListCriterionBase`. `IContentCheckCriterion` stays internal for now.
- A criterion's settings live in the check config under dotted keys: `criteria.<alias>.enabled`
  and `criteria.<alias>.<field>`. The model editor nests them on save and flattens them on load.
- A setting can show only when another has given values (`visibleWhen`: field key plus a list of
  values, so toggles and dropdowns both work). Internal for now.
- When every criterion that ran returns NotEvaluated, the topic's status is "not evaluated".
- Each criterion asks one question; avoid pairs where turning one off equals turning the other on.
- Number settings carry `[Range]`. The range reaches the settings screen as editorConfig min/max,
  and `ContentCheckPolicyValidator` refuses out-of-range values when a policy is saved, reusing
  the run-time rule code. There is no cross-field rule (minimum below maximum).
- Phrase lists (`IContentCheckPhraseLists`) are embedded per language (`Core/Resources/en.json`,
  `da.json`); a site file can add or remove. A list emptied by remove falls through to the next
  language.

**Why:** ootb-checks-wave-1 built six standard checks this way and the user settled these rules
(criteria UX review, PR #6 choices 1 and 2).
**How to apply:** a new standard check is a topic plus criteria, not a bespoke check. A new
number setting needs a `[Range]` that contains its default.
