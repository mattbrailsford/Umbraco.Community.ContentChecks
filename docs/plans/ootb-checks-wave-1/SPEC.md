# Spec: Out-of-the-box checks, Wave 1

> [!IMPORTANT]
> **5 guesses need your OK.**
>
> 1. **Default phrase lists** are the ones in "Phrase lists" below, written from the research (WebAIM, GOV.UK, Danish usage). A native Danish speaker should read the Danish list before release.\
>    *If not:* swap in a reviewed list; nothing else changes.
> 2. **Thresholds:** alt text 10 to 150 characters, link text up to 15 words, title up to 60 characters, description 70 to 160 characters, heading up to 120 characters. All are settings, all only warn.\
>    *If not:* different defaults; settings stay.
> 3. **Search appearance reads the page `<head>` only for title, description and robots**, and doesn't attribute them to fields. Every finding there takes the criterion's fixer (`Both`), so editors see it.\
>    *If not:* match `<title>` text to a field first, and drop it as Template when nothing matches.
> 4. **Broken links looks at links in Content Picker, Multinode Treepicker, Multi URL Picker, Media Picker and Rich Text**, at any block depth. Other editors (custom pickers) are ignored.\
>    *If not:* add editors to the list; a site can't add its own in Wave 1.
> 5. **Targets:** a markup topic adds under 50 ms on top of the existing page fetch for the demo Home page (19 blocks), and all six topics together run in under 2 s on it, on a dev machine.\
>    *If not:* different figures; measured the same way.

## Endpoints
No new endpoints. The results endpoint returns the core result model, so these fields appear in its JSON and in the generated client:

```text
ContentCheckResult                     # existing
  criteria: ContentCheckCriterionResult[]?   # new; null for non-topic checks

ContentCheckCriterionResult            # new
  alias: string                        # "alt-present"
  name: string                         # "Alt present"
  status: Pass | Warn | Fail | NotApplicable
  message: string                      # technical line, for Show details
  instruction: string?                 # plain words for editors
  fixer: Editor | Both                 # Template never reaches a result
  targets: ContentCheckTarget[]

ContentCheckTarget                     # existing
  propertyAlias: string?
  culture: string?
  segment: string?
  path: { propertyAlias, elementKey, index }[]?   # new; block path from the root
  element: { locator: string, snippet: string }?  # new; markup elements only
```

The summary endpoint (from `checks-results-redesign`) makes one row per criterion result that isn't `Pass` or `NotApplicable`, keyed `<checkKey>:<criterionAlias>`, with one place per target.

## Settings

```json
{
  "ContentChecks": {
    "PhraseLists": {
      "Path": "config/content-checks"
    }
  }
}
```

`Path` is relative to the content root. Files in it are named `<culture>.json` (`da.json`, `da-DK.json`, `de.json`). A missing folder is fine.

## Phrase lists

Each file (embedded or on disk) has the same shape. A site file adds to the embedded list for that culture; `remove` takes phrases out.

```json
{
  "genericLinkText": { "add": ["click here", "read more", "here", "more", "link"], "remove": [] },
  "altTextPlaceholder": { "add": ["image", "photo", "picture", "graphic", "untitled"] },
  "altTextPrefix": { "add": ["image of", "picture of", "photo of", "graphic of"] },
  "placeholderText": { "add": ["lorem ipsum", "TODO", "TBD", "XXX", "[insert"] },
  "boilerplateTitle": { "add": ["home", "untitled", "new page", "page"] }
}
```

Danish (`da.json`) adds: genericLinkText `klik her`, `læs mere`, `her`, `mere`, `link`; altTextPlaceholder `billede`, `foto`, `grafik`, `unavngivet`; altTextPrefix `billede af`, `foto af`, `grafik af`; placeholderText `indsæt`, `udfyld`; boilerplateTitle `forside`, `ny side`, `side`. Matching ignores case and surrounding whitespace.

## Rules

**Topics and criteria**
- **R1** A topic's `status` is the worst of its criteria's statuses (`Fail` > `Warn` > `Pass` > `NotApplicable`). All criteria off, or nothing to look at → `NotApplicable`.
- **R2** Each criterion has an "On" setting. Off criteria don't run and return nothing.
- **R3** A criterion returns at most one result per run. It lists every place it found; it never returns one result per element.
- **R4** A criterion result whose fixer resolves to `Template` is dropped and written to the log. It never reaches `criteria`, the stored result or the summary, and doesn't affect `status`.
- **R5** The log entry is one `Information` line per content item per run, listing each dropped finding's topic, criterion and element locator, plus the content key and culture.
- **R6** Criterion settings are saved in the check's existing config object, nested by criterion alias. Each criterion has `enabled` plus its own fields:

  ```json
  {
    "criteria": {
      "alt-present": { "enabled": true },
      "alt-length": { "enabled": true, "min": 10, "max": 150 },
      "alt-repeated": { "enabled": false }
    }
  }
  ```

  A criterion missing from `criteria`, or a field missing from its block, takes the criterion's default.

**Scope and attribution (markup topics)**
- **R7** Content area: the first `<main>`, else the first `[role="main"]`. When neither is found there is no content area: only elements that match a field are the editor's (ARCHITECTURE "Attribution", step 5), and one log line per item per run says so. Editors see nothing about it.
- **R8** Elements inside `header`, `footer`, `nav` or any `[data-contentchecks-ignore]` element are outside the content area, even when nested in `<main>`.
- **R9** Attribution follows ARCHITECTURE's "Attribution": content-area elements are matched first and each field occurrence is used once; outside elements only match leftover occurrences. An element in the content area or matched to a field is `Editor` (or `Both` where the criterion says so); anything else is `Template`.
- **R10** A matched element's target carries the field's `propertyAlias`, the block `path` when inside a block, and `element`. An element matching several fields gets one target per field. An unmatched element in the content area carries `element` only, its status is capped at `Warn` (a `Fail` becomes `Warn`), and its message ends "This comes from another page."
- **R10a** Image `src` and link `href` are compared with entities decoded and, for images, the query string removed. Heading text is compared with whitespace and non-breaking spaces collapsed; Rich Text text is entity-decoded, Text String values are not. The node name counts as a heading source.
- **R11** A markup topic that can't fetch the page returns `NotEvaluated`, as markup checks do today.

**Property topics**
- **R12** On the page (no cascade path) a property topic reads every property of the item and of every nested block, at any depth. On a cascaded element it reads that element's properties only.
- **R13** Variant properties are read for the run's culture and segment; invariant ones always.

**Phrase lists**
- **R14** Lookup order for a culture: site file for the full culture, embedded file for it, then the same for its language (`da`), then each language in Umbraco's `FallbackIsoCode` chain, then `en`. The first culture with any entries for that list wins; lists aren't merged across cultures.
- **R15** A malformed site file is skipped with a `Warning` log line at startup; the embedded list is used.

**Images** (markup, alias `images`, cost Metered)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `alt-present` | `<img>` with no `alt` and no `role="presentation"`/`none` | Both | Fail |
| `linked-image-alt` | Image marked decorative (`alt=""`) that is the only content of a link; a missing `alt` is `alt-present`'s | Editor | Fail |
| `alt-not-filename` | Alt equals the file name, or ends `.jpg`/`.jpeg`/`.png`/`.gif`/`.webp`/`.svg`/`.avif` | Editor | Fail |
| `alt-not-placeholder` | Alt is in `altTextPlaceholder`, or looks like a camera name (`DSC_1234`, `IMG_0042`) | Editor | Warn |
| `alt-no-prefix` | Alt starts with an `altTextPrefix` phrase | Editor | Warn |
| `alt-length` | Non-empty alt under `min` (10) or over `max` (150) characters | Editor | Warn |
| `alt-repeated` | Same non-empty alt on two or more images with different `src` | Editor | Warn |

- **R16** `alt=""` passes every criterion except `linked-image-alt`.

**Headings** (markup, alias `headings`, cost Metered)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `has-h1` "Has a main heading" | No `<h1>` on the page (page-wide) | Both | Fail |
| `single-h1` "Only one main heading" | More than one `<h1>` on the page (page-wide); none is `has-h1`'s | Both | Warn |
| `no-skipped-levels` | A heading more than one level below the previous one (H2 then H4), in the content area | Both | Warn |
| `not-empty` | Heading with no text after trimming whitespace and `&nbsp;` | Editor | Fail |
| `no-fake-headings` | A `<p>` whose only content is `<strong>`/`<b>` and under `max` (80) characters | Editor | Warn |
| `heading-length` | Heading over `max` (120) characters | Editor | Warn |

**Link text** (markup, alias `links`, cost Metered)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `has-text` | `<a href>` with no text, no `aria-label`, no `title`, and no image (a link whose image the run's Images check reports through `alt-present` or `linked-image-alt` is left to it) | Both | Fail |
| `not-generic` | Link text in `genericLinkText`, or a bare URL | Editor | Warn |
| `not-too-long` | Link text over `maxWords` (15) | Editor | Warn |
| `same-text-same-place` | Same text (ignoring case) linking to different URLs | Editor | Warn |
| `document-type-named` | Link to `.pdf`/`.docx`/`.xlsx`/`.pptx` whose text doesn't name the type | Editor | Warn |
| `new-window-announced` | `target="_blank"` with no "new window"/"nyt vindue" hint in text, `aria-label` or `title` | Both | Off |
| `crawlable` | `href="#"`, `href="javascript:…"`, or `<a>` with no `href` | Both | Warn |

- **R17** `aria-label` counts as link text for every criterion.
- **R17a** `has-text` skips a link only when the run's Images check will report one of its images: `alt-present` on and the image has no `alt`, or `linked-image-alt` on and the image is a lone `alt=""` image in the link. With no Images check in the run, or the matching criterion off, `has-text` reports the nameless link itself. If the Images check errors (NotEvaluated), `has-text` still skips: both are metered and run, or are skipped, together. A Links result is cached per run composition: it also keys on whether Images is in the run and its `alt-present` / `linked-image-alt` on/off state.

**Search appearance** (markup, page-wide, alias `search-appearance`, cost Metered)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `title-present` | No `<title>`, or empty | Both | Fail |
| `title-not-boilerplate` | Title equals the site name only, or is in `boilerplateTitle` | Both | Warn |
| `title-length` | Title over `max` (60) characters, counted on decoded text; a missing title is `title-present`'s | Editor | Warn |
| `title-not-repetitive` | A word appears more than `maxRepeats` (2) times | Editor | Warn |
| `description-present` | No `<meta name="description">`, or empty | Both | Warn |
| `description-length` | Under `min` (70) or over `max` (160) characters; a missing description is `description-present`'s | Editor | Warn |
| `not-hidden` | `noindex` or `none` in a robots meta tag (switch the criterion off for pages meant to be hidden) | Both | Fail |
| `canonical-points-here` | `<link rel="canonical">` pointing to a different URL than the page's own | Both | Warn |

- **R18** Messages for length criteria say the text "may be cut off in search results". Never "bad for ranking".

**Broken links** (property, alias `link-targets`, cost Free)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `target-exists` | A picked or linked document or media item that no longer exists | Editor | Fail |
| `target-not-trashed` | Target is in the recycle bin | Editor | Fail |
| `target-published` | Target document isn't published in the run's culture; scheduled to publish counts as fine | Editor | Warn |

**Leftover placeholder text** (property, alias `placeholder-text`, cost Free)

| Criterion | Finds | Fixer | Default |
|---|---|---|---|
| `no-placeholder` | A text, textarea or Rich Text value containing a `placeholderText` phrase (whole word, case ignored; `[insert` as typed) | Editor | Fail |

## Check settings modal
Opens from a policy's "Add check" or a check row's edit, as today.

![Check settings modal mockup](./mockups/check-settings.png)

[Mockup source](./mockups/check-settings.html)

| When | The screen |
|---|---|
| A topic is added | General box as today, then a "Criteria" box for ungrouped criteria, then one box per named group |
| A criterion is switched off | Its other settings are hidden, and keep their values for when it is switched back on |
| A criterion is switched on | Its other settings show, indented under its toggle |
| A non-topic check (Required property, Rubric) | Unchanged |

- Each criterion is a toggle row with its name and one-line description. The toggle shows no text of its own (the name is the row label). Its other fields follow it, in the same box, indented.
- A field can carry `visibleWhen`: the key of another field plus a list of values. It shows only while that field's current value is one of the values (`true` for a toggle, option values for a dropdown, any value otherwise). It is re-checked live as the editor changes values, and a hidden field keeps its stored value. Every criterion setting is linked to `criteria.<alias>.enabled` = `[true]` automatically.
- Criterion display names: the length criteria (`heading-length`, `alt-length`, `title-length`, `description-length`, `not-too-long`) are all "Length"; `target-not-trashed` is "Target not trashed". Aliases do not change.
- Stored config from before the `one-h1` split (a `criteria.one-h1` block) and from before "Expect noindex" was removed is ignored.
- A group's heading is translated from `#ccFieldGroups_<group>Label`. A missing translation shows the raw key, as for field groups today.
- The General box only ever holds the standard settings (name, requirement level, if not evaluated).
- The "Criteria" box comes from the key `#ccFieldGroups_criteriaLabel`. It is left out when every criterion has a named group.
- Named groups appear in the order their first criterion is listed by the topic.
- Built-in groups (the rest of each topic's criteria go in "Criteria"):
  - **Images:** `altTextQuality` "Alt text quality" (not-filename, not-placeholder, no-prefix, length, repeated).
  - **Link text:** `linkText` "Link text" (has-text, not-generic, not-too-long, same-text-same-place).
  - **Search appearance:** `title` "Page title" (title-*), `description` "Meta description" (description-*).
  - **Headings, Broken links, Leftover placeholder text:** none.
- Defaults come from the criterion: switched-on state and thresholds above.

## Show details
The admin details table on the Checks view (from `checks-results-redesign`).

![Show details mockup](./mockups/show-details.png)

[Mockup source](./mockups/show-details.html)

| When | The screen |
|---|---|
| A topic ran | One row per criterion result, the criterion name under the check name |
| A topic's criteria all passed | One row for the topic, "All N criteria passed" |
| A non-topic check | One row, as today |

## Targets
- See guess 5: under 50 ms per markup topic on top of the fetch, under 2 s for all six on the demo Home page.
- The page is fetched and parsed once per run, however many markup topics run (as today).
