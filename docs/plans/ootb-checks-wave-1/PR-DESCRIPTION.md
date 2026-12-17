[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1)

> [!IMPORTANT]
> **12 choices were made without you.** Please check each one.
>
> **1. Design: criterion settings rules**\
> Plan said: Nothing about server-side checks on a criterion's min/max rules\
> Built: [rules are sent to the screen but never enforced on save](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Config/ContentCheckConfigSchemaBuilder.cs)
>
> - **A. Leave it for now, file a follow-up** *(recommended)*
> - B. Enforce the rules on the server in this PR
>
> **2. Behavior: a phrase list emptied by "remove"**\
> Plan said: R14, an empty list falls through to the next language\
> Built: [a list emptied by a site file's remove counts as no entries and falls through](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/PhraseLists/ContentCheckPhraseLists.cs#L102)
>
> - **A. Keep it as the plan says** *(recommended)*
> - B. An emptied list stays empty, so the check has nothing to flag
>
> **3. Behavior: speed targets**\
> Plan said: under 50 ms per markup topic after the page fetch, under 2 s for all six (never agreed)\
> Built: measured on the demo Home page, 3 to 80 ms per topic (55 to 80 ms includes the shared page build), about 80 ms for a full run
>
> - **A. Accept these figures** *(recommended)*
> - B. Set different targets
>
> **4. Behavior: a block's field reported twice**\
> Plan said: R12, a page run reads nested blocks, and a block's own policy reads that block\
> Built: [a field in a block can show up once from the page run and once from the block's policy](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Topics/PropertyTopicContentCheckBase.cs)
>
> - **A. Keep it as R12 reads** *(recommended)*
> - B. Merge the two into one row in the summary
>
> **5. Behavior: absolute image and link addresses**\
> Plan said: Nothing about absolute addresses\
> Built: [addresses are matched in relative form, so an absolute src or href is treated as not from a field](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Markup/ContentCheckAttributionBuilder.cs#L79)
>
> - **A. Accept for Wave 1** *(recommended)*
> - B. Also match absolute addresses against the site's own host
>
> **6. Behavior: a footer link with the same address as a content link**\
> Plan said: AC8, the last same-address element takes all unused occurrences\
> Built: a footer link sharing an address with a Rich Text link can end up marked as a template problem and dropped
>
> - **A. Accept for Wave 1** *(recommended)*
> - B. Match by position as well as address
>
> **7. Behavior: fake-heading and skipped-level rules**\
> Plan said: "under max" characters; judge the page\
> Built: [bold-only paragraphs of max characters or fewer are flagged](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Topics/Headings/NoFakeHeadingsCriterion.cs#L28). Both this and no-skipped-levels judge the content area only, so a page with no `<main>` passes
>
> - **A. Keep as built** *(recommended)*
> - B. Use "under max" exactly as the plan words it
>
> **8. Behavior: empty heading blamed on the editor**\
> Plan said: R10, an unmatched content-area element is capped at Warn and blamed on another page\
> Built: an empty heading in the content area is the editor's, so "not empty" can Fail
>
> - **A. Keep as built** *(recommended)*
> - B. Cap it at Warn like other unmatched elements
>
> **9. Behavior: demo seed lowers a check**\
> Plan said: Nothing about changing existing demo policies\
> Built: [Meta description required goes from Mandatory to Recommended, also on already-seeded demo databases](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/scripts/templates/ContentChecksPolicySeed.cs#L171). A failing Mandatory check skips every Metered check, so the topics would never run on Home
>
> - **A. Keep it (demo site only)** *(recommended)*
> - B. Fill in Home's meta description instead
>
> **10. Behavior: a link around an image is reported once**\
> Plan said: Nothing about a link that holds only an image\
> Built: [a link with no text is skipped by "has text" only when the Images check is in the run with the matching criterion on (alt-present for a missing alt, linked-image-alt for alt=""); otherwise "has text" reports it](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Topics/Links/)
>
> - **A. Keep as built** *(recommended)*
> - B. Always skip image links in "has text", whatever Images is doing
>
> **11. UI: Show details table layout**\
> Plan said: mockup `show-details.png`\
> Built: [existing column order (Result, Level, Check, Where)](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/components/checks-details.element.ts#L116). No "policy · N other criteria" sub-line and no "for 9 images" tail. Passing criteria are hidden behind "Show N passed checks" and Not applicable ones are not shown
>
> - **A. Keep as built** *(recommended)*
> - B. Add the sub-line and tail from the mockup
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/mockups/show-details.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/followups-C-show-details.png?raw=true) |
>
> **12. UI: block name in the Where column**\
> Plan said: mockup shows block names\
> Built: Where shows the block's position (`contentRows #2 › field`), not its name
>
> - **A. Keep the position for now** *(recommended)*
> - B. Show the block's name
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/mockups/show-details.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/T25-show-details.png?raw=true) |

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
| ![Settings before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-before.png?raw=true) | ![Settings after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-after.png?raw=true) |

You asked for a criteria clean-up, so settings now show only when they apply (for example, Length settings appear only when Length is on), and criteria have clearer names. Before and after:

Headings, before and after:

| Before | After |
|---|---|
| ![Headings before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-headings-before.png?raw=true) | ![Headings after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-headings-after.png?raw=true) |

Images, before and after:

| Before | After |
|---|---|
| ![Images before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-images-before.png?raw=true) | ![Images after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-images-after.png?raw=true) |

Search appearance, before and after:

| Before | After |
|---|---|
| ![Search appearance before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-search-before.png?raw=true) | ![Search appearance after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/check-settings-criteria-search-after.png?raw=true) |

Show details, before and after:

| Before | After |
|---|---|
| ![Details before](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/checks-details-before.png?raw=true) | ![Details after](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/screenshots/checks-details-after.png?raw=true) |

## How to verify

Demo site: https://localhost:44355 (sign in with the demo admin account).

1. Open Checks › Policies › Home page and open the settings of the Images row. You should see grouped boxes with translated headings and no raw `#ccFieldGroups_` keys. Turn a criterion off: its settings should hide, and show again with their old values when you turn it back on.
2. Change the alt text minimum, save, and reopen. The value should stay.
3. Open Content › Home › Checks tab and click Check again. Home should show results for all six topics.
4. Click Show details. Search appearance problems show as their own rows, and passing criteria are rolled into one "All N criteria passed" row per topic.
5. Click Show passed checks. The rolled-up rows should appear.
6. Edit a draft of Home to add a skipped heading, a link with the text "click here", a link to an unpublished page, and the text "lorem ipsum". Check again. Each problem should get its own row naming the field and block, and nav and footer links should not appear.
7. Restore Home to its published state.

## Good to know

- The demo database must be recreated before running checks: the initial migration was edited on trunk, so an old demo DB fails with "no such column ChecksJson".
- When every criterion that ran is Not evaluated, the topic is Not evaluated (decided by you on 16-12-2026).
- You asked for the criteria changes: "Has a main heading" and "Only one main heading" replace "one h1", "Allow several" and "Expect noindex" are gone (turn the criterion off instead), and length criteria are all named "Length". Old stored "one h1" settings are ignored, not migrated.
- The old Image alt text and H1 heading checks are deleted; the Images and Headings topics replace them.
- The demo layout gets a `<main>` element from a startup seed, because markup topics only blame editors for what is inside the content area.
- On SQLite the demo's result write sometimes waits 30 s on "database is locked". It is not caused by the checks' own cost, and the cause is unknown.
- Three follow-up batches (tests, small fixes, tidy-ups) are already in. Remaining ones in the build notes will be filed as issues, not fixed here.
- Tests passing: unit 582, persistence 6, integration 54, frontend 225.

## Change outline

How a run flows through a topic, from page fetch to the result row:

![Main flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/docs/plans/ootb-checks-wave-1/diagrams/main-flow.svg?raw=true)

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
<summary>Checked and fine (12)</summary>

- Every criterion is registered with an explicit `Add<T>()` as a safety net next to attribute discovery ([ContentChecksBuilderExtensions.cs#L98](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/src/Umbraco.Community.ContentChecks.Core/Configuration/ContentChecksBuilderExtensions.cs#L98)).
- New default interface members on `IContentCheckSnapshot` do not break other implementers.
- Dotted criterion aliases are refused when the schema is first built, not at startup (criteria are internal).
- The demo `<main>` wrap is a startup seed that survives Clean updates ([ContentChecksMainWrapSeed.cs](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/2480415d258c154fd89bf202c0abbfcf762369ab/scripts/templates/ContentChecksMainWrapSeed.cs)).
- A page's `og:site_name` counts as a second site name for the title rule.
- Link targets uses `IContentService` because the plan's `IDocumentService` does not exist.
- Phrase matching is one case-insensitive whole-word pattern per run with a 1 s timeout.
- A duplicate key in link JSON gives no links at all, and the spec now says so.
- Advice is not added to the summary place identity; no doc mentions it.
- Image `src` keeps its case when matched; only repeated alt text compares ignoring case.
- Link targets keeps its own language service for the default-language check.
- Links results are cached per run mix (new internal run-dependency), so the Images on/off state is part of the cache key.

</details>

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

<!-- described-at: 2480415d258c154fd89bf202c0abbfcf762369ab -->
