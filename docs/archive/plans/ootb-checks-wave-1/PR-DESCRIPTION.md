[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1)

> [!IMPORTANT]
> **3 choices were made without you.** Please check each one.
>
> **1. Behavior: number limits reach the screen**\
> Plan said: Nothing about limits on number settings (you asked for them)\
> Built: [the `[Range]` min and max are passed to the number input as its editor config, so the box stops out-of-range values as well as the save check](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/src/Umbraco.Community.ContentChecks.Core/Config/ContentCheckConfigSchemaBuilder.cs)
>
> - **A. Keep it** *(recommended)*
> - B. Check limits on save only, leave the input free
>
> **2. UI: quote line for an image**\
> Plan said: Nothing about the quote line text for images\
> Built: [an image always quotes its file name, even when it has alt text](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/src/Umbraco.Community.ContentChecks.Core/Markup/ContentCheckQuote.cs)
>
> - **A. Always the file name** *(recommended)*
> - B. Quote the alt text when there is one
>
> **3. UI: quote marks are not translated**\
> Plan said: Nothing about quote marks\
> Built: the quote line wraps the text in plain quote marks, not a translated term
>
> - **A. Keep plain marks** *(recommended)*
> - B. Add a translated term so each language can set its own marks

## Why the change

Sites now get six useful content checks (Images, Headings, Links, Link targets, Placeholder text and Search appearance) on install, and editors see which problems are theirs and which belong to the template.

## What it looks like

**Where to find it:**
- Settings: Checks › Policies › a policy › a topic check's settings (grouped criteria).
- Details: Content › a page › Checks tab › Check again › Show details › Show passed checks.

**Who can see it:** Anyone who can already open the Checks screens. No new permissions.

Check settings, before and after:

| Before | After |
|---|---|
| ![Settings before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-before.png?raw=true) | ![Settings after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-after.png?raw=true) |

You asked for a criteria clean-up, so settings now show only when they apply (for example, Length settings appear only when Length is on), and criteria have clearer names. Before and after:

Headings, before and after:

| Before | After |
|---|---|
| ![Headings before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-headings-before.png?raw=true) | ![Headings after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-headings-after.png?raw=true) |

Images, before and after:

| Before | After |
|---|---|
| ![Images before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-images-before.png?raw=true) | ![Images after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-images-after.png?raw=true) |

Search appearance, before and after:

| Before | After |
|---|---|
| ![Search appearance before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-search-before.png?raw=true) | ![Search appearance after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-search-after.png?raw=true) |

Check picker and policy check list now show a name, description and icon for each check:

| Check picker | Policy checks |
|---|---|
| ![Check picker icons](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/check-picker-icons.png?raw=true) | ![Policy checks icons](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/policy-checks-icons.png?raw=true) |

Each issue now has a quote line saying which item it means (heading text, link text, image file name):

![Quote line under each issue](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/checks-quote-line.png?raw=true)

Settings no longer indent linked fields, so toggles and inputs share one left edge:

| Before | After |
|---|---|
| ![Settings with indent](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/settings-before-indent.png?raw=true) | ![Settings without indent](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/settings-no-indent.png?raw=true) |

Show details, before and after:

| Before | After |
|---|---|
| ![Details before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/checks-details-before.png?raw=true) | ![Details after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/screenshots/checks-details-after.png?raw=true) |

## How to verify

Demo site: https://localhost:44355 (sign in with the demo admin account).

1. Open Checks › Policies › Home page and open the settings of the Images row. You should see grouped boxes with translated headings and no raw `#ccFieldGroups_` keys. Turn a criterion off: its settings should hide, and show again with their old values when you turn it back on.
2. Change the alt text minimum, save, and reopen. The value should stay.
3. Open Content › Home › Checks tab and click Check again. Home should show results for all six topics.
4. Click Show details. Search appearance problems show as their own rows, and passing criteria are rolled into one "All N criteria passed" row per topic.
5. Click Show passed checks. The rolled-up rows should appear.
6. Edit a draft of Home to add a skipped heading, a link with the text "click here", a link to an unpublished page, and the text "lorem ipsum". Check again. Each problem should get its own row naming the field and block, and nav and footer links should not appear.
7. Set the alt text minimum to 0 or 5000 and save. The input should stop you, and a direct save request should be refused with "Invalid check settings".
8. In Show details, each issue should show a quote line under it. In the check picker, each check should have an icon and description.
9. Restore Home to its published state.

## Good to know

- The demo database must be recreated before running checks: the initial migration was edited on trunk, so an old demo DB fails with "no such column ChecksJson".
- When every criterion that ran is Not evaluated, the topic is Not evaluated (decided by you on 16-12-2026).
- You asked for the criteria changes: "Has a main heading" and "Only one main heading" replace "one h1", "Allow several" and "Expect noindex" are gone (turn the criterion off instead), and length criteria are all named "Length". Old stored "one h1" settings are ignored, not migrated.
- The old Image alt text and H1 heading checks are deleted; the Images and Headings topics replace them.
- The demo layout gets a `<main>` element from a startup seed, because markup topics only blame editors for what is inside the content area.
- On SQLite the demo's result write sometimes waits 30 s on "database is locked". It is not caused by the checks' own cost, and the cause is unknown.
- Three follow-up batches (tests, small fixes, tidy-ups) are already in. Remaining ones in the build notes will be filed as issues, not fixed here.
- A bad policy save now throws `ContentCheckPolicyValidationException`, which inherits `InvalidOperationException`. Outside code that catches that around `SavePolicyAsync` to spot an alias clash can mistake a validation failure for one.
- Checks have an optional `Icon` on `[ContentCheck]` (default interface member, so existing checks still compile). The check names Link text, Broken links and Leftover placeholder text replace the old ones; aliases are unchanged.
- Tests passing: unit 646, persistence 6, integration 61, frontend 231.

## Change outline

How a run flows through a topic, from page fetch to the result row:

![Main flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/docs/plans/ootb-checks-wave-1/diagrams/main-flow.svg?raw=true)

New code in Core, by area:

```text
Umbraco.Community.ContentChecks.Core/
  Criteria/        + criterion contract, attribute, base classes, discovery collection
  Topics/          + TopicContentCheckBase, Property and Markup bases, config schema
    Images/ Headings/ Links/ LinkTargets/ PlaceholderText/ SearchAppearance/
                   + 6 topic checks, 32 criteria
  Markup/          + page model, attribution (field vs other page vs template)
  Fields/          + field reader, link value parser, element type lookup
  PhraseLists/     + embedded en/da lists, optional site file
  Checks/          ~ result gains criteria; targets gain block path and element
  Markup/Checks/   - ImageAltTextCheck, H1HeadingCheck
```

Result contract, new parts only:

```diff
 ContentCheckResult
+  criteria: ContentCheckCriterionResult[]?
 ContentCheckTarget
+  path: { propertyAlias, elementKey, index }[]?
+  element: { locator, snippet }?
```

Settings and front end:

| Area | Change |
|---|---|
| Config | Criterion settings nest under `criteria.<alias>`; groups set the settings boxes |
| `cc-model-editor` | Reads and writes dotted keys, shows translated group headings |
| Checks details | One row per problem criterion; passes rolled up |
| New setting | `ContentChecks:PhraseLists:Path` (site phrase files) |

<details>
<summary>Checked and fine (24)</summary>

- Every criterion is registered with an explicit `Add<T>()` as a safety net next to attribute discovery ([ContentChecksBuilderExtensions.cs#L98](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/src/Umbraco.Community.ContentChecks.Core/Configuration/ContentChecksBuilderExtensions.cs#L98)).
- New default interface members on `IContentCheckSnapshot` do not break other implementers.
- Dotted criterion aliases are refused when the schema is first built, not at startup (criteria are internal).
- The demo `<main>` wrap is a startup seed that survives Clean updates ([ContentChecksMainWrapSeed.cs](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/c615db6cd85e55eb9913682cf233f8e1cea2c415/scripts/templates/ContentChecksMainWrapSeed.cs)).
- A page's `og:site_name` counts as a second site name for the title rule.
- Link targets uses `IContentService` because the plan's `IDocumentService` does not exist.
- Phrase matching is one case-insensitive whole-word pattern per run with a 1 s timeout.
- A duplicate key in link JSON gives no links at all, and the spec now says so.
- Advice is not added to the summary place identity; no doc mentions it.
- Image `src` keeps its case when matched; only repeated alt text compares ignoring case.
- Link targets keeps its own language service for the default-language check.
- Links results are cached per run mix (new internal run-dependency), so the Images on/off state is part of the cache key.
- You decided: the server refuses settings that break their rules on save, with `[Range]` limits on every number setting (old choice 1).
- You decided: a block's field reported by both a page policy and the block's policy stays as two rows (old choice 4).
- You decided: absolute addresses on the site's own hosts are matched to fields (old choice 5).
- You accepted: a phrase list emptied by "remove" falls through to the next language (old choice 2).
- You accepted: speed figures of 3 to 80 ms per topic, about 80 ms for a full run (old choice 3).
- You accepted: a footer link sharing an address with a content link can be dropped as a template problem (old choice 6).
- You accepted: fake-heading rule flags bold-only paragraphs of max characters or fewer, and heading rules judge the content area only (old choice 7).
- You accepted: an empty heading in the content area is the editor's, so it can Fail (old choice 8).
- You accepted: the demo seed lowers Meta description required to Recommended (old choice 9).
- You accepted: a link around an image is skipped by "has text" only when Images covers it (old choice 10).
- You accepted: Show details keeps the existing column order, no sub-line or tail (old choice 11).
- You accepted: the Where column shows a block's position, not its name (old choice 12).

</details>

**Plan archived:** the plan folder moves to `docs/archive/plans/ootb-checks-wave-1/` in this PR. The move needs no review; what it saved in `.claude/memory/topics-and-criteria-decision.md` and `.claude/memory/markup-attribution-decision.md` does.

<!-- described-at: c615db6cd85e55eb9913682cf233f8e1cea2c415 -->

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3ckBvGqh6k7YLL6NG2v

