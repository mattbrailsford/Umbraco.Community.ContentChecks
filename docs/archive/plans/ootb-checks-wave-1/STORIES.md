# Stories: Out-of-the-box checks, Wave 1

**14 stories, 116 criteria.** Story ids are used by `PLAN.md` and the spec files, so never renumber them.

> [!IMPORTANT]
> **1 guess needs your OK.**
>
> 1. **Ready and Done below are the plugin's starting points**, not agreed with the team. Done adds "the lint and format check passes", which this repo's builder already runs.\
>    *If not:* tell me what to add or drop; nothing else changes.

**Core**

- [S1](#s1-topics-run-their-criteria) Topics run their criteria, 9 criteria
- [S2](#s2-criteria-settings-in-the-check-settings-modal) Criteria settings in the check settings modal, 9 criteria
- [S3](#s3-phrase-lists-per-language) Phrase lists per language, 8 criteria
- [S4](#s4-markup-problems-are-sorted-between-editor-and-template) Markup problems are sorted between editor and template, 13 criteria
- [S5](#s5-property-topics-read-the-page-and-its-blocks) Property topics read the page and its blocks, 5 criteria

**Topics**

- [S6](#s6-images) Images, 12 criteria
- [S7](#s7-headings) Headings, 9 criteria
- [S8](#s8-link-text) Link text, 11 criteria
- [S9](#s9-search-appearance) Search appearance, 13 criteria
- [S10](#s10-broken-links) Broken links, 7 criteria
- [S11](#s11-leftover-placeholder-text) Leftover placeholder text, 5 criteria

**Results**

- [S12](#s12-criterion-results-in-the-checks-view) Criterion results in the Checks view, 7 criteria

**Shipping**

- [S13](#s13-old-checks-replaced) Old checks replaced, 5 criteria
- [S14](#s14-fast-enough-to-run-on-save) Fast enough to run on save, 3 criteria

<details>
<summary>Ready and Done</summary>

**Ready:** role, capability and value are stated and not hollow; Given/When/Then criteria cover the happy path; out of scope is explicit; the story passes INVEST.

**Done:** every criterion passes as an executable spec (from `bdd-specs`), sad-path criteria included; the reviewer passes the task; `dotnet format --verify-no-changes` and `npm run lint` pass.

</details>

---

## S1: Topics run their criteria

As a **site admin**,
I want one check per topic (Images, Links and so on) that runs several small criteria,
so that a policy stays short and each kind of problem is still reported on its own.

Out of scope: a public interface for third-party criteria (internal in Wave 1).

**Happy path**

AC1 — Worst status wins
  Given a topic whose criteria return `Pass`, `Warn` and `Fail`
  When the topic runs
  Then the topic's `status` is `Fail`

AC2 — Nothing to look at
  Given a topic whose criteria all return `NotApplicable`
  When the topic runs
  Then the topic's `status` is `NotApplicable`

AC3 — One result per criterion
  Given a criterion that finds three problem images
  When the topic runs
  Then `criteria` holds one result for that criterion with three `targets`

AC4 — Criterion results are stored
  Given a topic run that returned criterion results
  When the stored result is read back
  Then its `criteria` list matches what the topic returned

AC5 — Non-topic checks are unchanged
  Given a Required property check
  When it runs
  Then its result's `criteria` is null

**Sad path**

AC6 — Switched-off criterion
  Given a criterion whose "On" setting is false
  When the topic runs
  Then that criterion returns no result

AC7 — All criteria off
  Given a topic with every criterion switched off
  When the topic runs
  Then the topic's `status` is `NotApplicable`

AC8 — Template result dropped
  Given a criterion result whose fixer resolves to `Template`
  When the topic runs
  Then that result is not in `criteria` and does not change `status`

AC9 — Template result logged
  Given two criterion results whose fixer resolves to `Template` for one content item
  When the topic runs
  Then one `Information` log entry lists both, with topic, criterion, element locator, content key and culture

---

## S2: Criteria settings in the check settings modal

As a **site admin**,
I want each topic's criteria in grouped boxes under the standard settings,
so that I can switch criteria on or off and change their limits without a long form.

Out of scope: a new settings component.

**Happy path**

AC1 — Settings keys
  Given an Images check with "Length" minimum set to 20
  When the check is saved
  Then its config holds `criteria.alt-length.min` = 20, nested under `criteria` → `alt-length`

AC2 — General box stays standard
  Given the Configure Images modal
  When it opens
  Then the General box holds only Name, Requirement level and If not evaluated

AC3 — Ungrouped criteria box
  Given a topic with criteria that have no group
  When the modal opens
  Then those criteria sit in a box headed by `#ccFieldGroups_criteriaLabel` ("Criteria"), right after General

AC4 — Named group box
  Given the Images topic
  When the modal opens
  Then a box headed "Alt text quality" (`#ccFieldGroups_altTextQualityLabel`) holds Not a file name, Not placeholder text, No "image of" prefix, Length and Not repeated, in that order

AC5 — Criterion row
  Given any criterion in the modal
  When it renders
  Then its first row is a toggle labelled with the criterion's name and its one-line description, and the toggle shows no text of its own

AC6 — Defaults
  Given a new Images check
  When the modal opens
  Then "Not repeated" is off, every other criterion is on, and Length shows 10 and 150

AC9 — Missing settings take defaults
  Given an Images check saved before "Not repeated" existed, so `criteria` has no `alt-repeated` block
  When the check runs
  Then `alt-repeated` uses its default (off)

**Sad path**

AC7 — No ungrouped criteria
  Given a topic whose criteria all have a named group
  When the modal opens
  Then there is no "Criteria" box

AC8 — Switched-off criterion hides its settings and keeps their values
  Given Length switched off with minimum 20
  When the check is saved and reopened
  Then the minimum is hidden
  And switching Length back on shows the minimum as 20

---

## S3: Phrase lists per language

As a **site admin** on a Danish or English site,
I want the word lists (generic link text, placeholder words) in my content's language, and a file to add my own,
so that checks catch "læs mere" as well as "read more" without a settings screen.

Out of scope: an editing screen, languages other than English and Danish built in.

**Happy path**

AC1 — Built-in English
  Given no site files
  When `genericLinkText` is asked for `en-US`
  Then it contains "click here", "read more", "here", "more" and "link"

AC2 — Built-in Danish
  Given no site files
  When `genericLinkText` is asked for `da-DK`
  Then it contains "klik her" and "læs mere"

AC3 — Site file adds
  Given `config/content-checks/da.json` adding "se mere" to `genericLinkText`
  When `genericLinkText` is asked for `da-DK`
  Then it contains "se mere" and "læs mere"

AC4 — Site file removes
  Given a site `en.json` removing "more" from `genericLinkText`
  When `genericLinkText` is asked for `en-GB`
  Then it does not contain "more"

AC5 — Umbraco fallback language
  Given a `nb-NO` language whose fallback language is `da-DK`, and no Norwegian lists
  When `genericLinkText` is asked for `nb-NO`
  Then the Danish list is returned

AC6 — Path setting
  Given `ContentChecks:PhraseLists:Path` set to `App_Data/phrases`
  When the site starts
  Then site files are read from that folder

**Sad path**

AC7 — Unknown language
  Given a `de-DE` content culture with no German list and no fallback language
  When `genericLinkText` is asked for `de-DE`
  Then the English list is returned

AC8 — Malformed site file
  Given a site `da.json` that is not valid JSON
  When the site starts
  Then a `Warning` is logged and the built-in Danish list is used

---

## S4: Markup problems are sorted between editor and template

As a **content editor**,
I want to see only the page problems I can fix, pointed at the field they came from,
so that I'm never asked to fix the site's template.

Out of scope: a render hook that marks editor content; blocks inside Rich Text; CSS background images; tracing content shown from another page to its source (site-wide work).

**Happy path**

AC1 — Content area from `<main>`
  Given a page with a `<main>` element
  When the page model is built
  Then the content area is that `<main>`

AC2 — Content area from role
  Given a page with no `<main>` and one `[role="main"]` element
  When the page model is built
  Then the content area is that element

AC3 — Exclusions inside main
  Given a `<nav>` inside `<main>`
  When the page model is built
  Then links in that `<nav>` are outside the content area

AC4 — Image in a field
  Given an image picked in block `contentRows > heroBanner` and rendered inside `<main>` with `?width=800` on its `src`
  When the page model is built
  Then the image's target has `propertyAlias` `image`, the block `path`, and an `element` locator

AC5 — Rich Text local link
  Given a Rich Text field with a `{localLink:…}` link to the Pricing page, rendered as `/pricing/`
  When the page model is built
  Then the link is attributed to that Rich Text field

AC6 — Heading text
  Given a Rich Text heading `Fish &amp; Chips&nbsp; with <em>style</em>`
  When the page model is built
  Then the rendered heading "Fish & Chips with style" is attributed to that field

AC7 — Text String heading not decoded
  Given a Text String value `Q&A &amp; more` used as a heading
  When the page model is built
  Then the rendered heading is attributed to that Text String

AC8 — Several matching fields
  Given the same image in a Rich Text field and an image block
  When the page model is built
  Then the image has one target per field

AC9 — Outside main, matched leftover
  Given footer social links that are fields on Home and appear nowhere in `<main>`
  When Home's page model is built
  Then those links are attributed to Home's fields as `Editor`

**Sad path**

AC10 — Nav link sharing a content URL
  Given a nav link to `/features/` and a Rich Text link to `/features/` in `<main>`
  When the page model is built
  Then the nav link is `Template`

AC11 — Unmatched in the content area
  Given an article card in `<main>` whose image alt text is missing and matches no field
  When the Images topic runs
  Then the result is `Warn`, not `Fail`, with only an `element` target and a message ending "This comes from another page."

AC12 — No content area: unmatched dropped
  Given a page with neither `<main>` nor `[role="main"]`
  When an image matching no field has no alt text
  Then the finding is `Template` and is not shown

AC13 — No content area: logged
  Given a page with neither `<main>` nor `[role="main"]`
  When the markup topics run
  Then one `Information` log entry for that item and run says no content area was found

---

## S5: Property topics read the page and its blocks

As a **site admin**,
I want one policy on a page type to check that page's blocks too,
so that I don't need a policy on every block type.

**Happy path**

AC1 — Nested blocks on the page
  Given a page with placeholder text in `contentRows > faqRow > items > faqItem.answer`
  When Leftover placeholder text runs on the page
  Then the result's target has `propertyAlias` `answer` and the full block `path`

AC2 — Every property listed
  Given an item with a Text String, a Textarea and a Rich Text property
  When the field reader lists its values
  Then all three are listed with their alias and editor alias

AC3 — Cascaded element only
  Given Leftover placeholder text running on a cascaded `faqItem` element
  When it reads values
  Then it reads only that element's properties

AC4 — Variant values
  Given a variant property with "lorem ipsum" in `da-DK` only
  When Leftover placeholder text runs for `en-US`
  Then it passes

**Sad path**

AC5 — Invariant values in every culture
  Given an invariant property with "lorem ipsum"
  When Leftover placeholder text runs for `da-DK`
  Then it fails

---

## S6: Images

As a **content editor**,
I want to be told when an image's alt text is missing or unhelpful,
so that people using screen readers know what the image shows.

**Happy path**

AC1 — Alt present: missing
  Given an `<img>` with no `alt` and no `role`
  When Images runs
  Then `alt-present` is `Fail`

AC2 — Alt present: decorative
  Given an `<img alt="">` not inside a link
  When Images runs
  Then every criterion passes for it

AC3 — Alt present: presentation role
  Given an `<img role="presentation">` with no `alt`
  When Images runs
  Then `alt-present` passes

AC4 — Linked image
  Given a link whose only child is `<img alt="">`
  When Images runs
  Then `linked-image-alt` is `Fail`

AC5 — File name
  Given alt text "hero-banner.jpg"
  When Images runs
  Then `alt-not-filename` is `Fail`

AC6 — Placeholder word
  Given alt text "billede" on a `da-DK` page
  When Images runs
  Then `alt-not-placeholder` is `Warn`

AC7 — Camera name
  Given alt text "DSC_1234"
  When Images runs
  Then `alt-not-placeholder` is `Warn`

AC8 — Prefix
  Given alt text "image of a harbour at dusk"
  When Images runs
  Then `alt-no-prefix` is `Warn`

AC9 — Too short
  Given alt text "Harbour" (7 characters) and the default minimum of 10
  When Images runs
  Then `alt-length` is `Warn`

AC10 — Too long
  Given alt text of 151 characters and the default maximum of 150
  When Images runs
  Then `alt-length` is `Warn`

AC11 — Repeated
  Given "Not repeated" switched on and two images with different `src` and the alt text "Our team"
  When Images runs
  Then `alt-repeated` is `Warn` with two targets

**Sad path**

AC12 — Repeated is off by default
  Given a new Images check and two images sharing alt text
  When Images runs
  Then there is no `alt-repeated` result

---

## S7: Headings

As a **content editor**,
I want to be told when headings are missing, empty or out of order,
so that the page outline makes sense to screen readers and search engines.

**Happy path**

AC1 — No H1
  Given a page with no `<h1>`
  When Headings runs
  Then `has-h1` is `Fail`

AC2 — Several H1s
  Given a page with two `<h1>` elements
  When Headings runs
  Then `single-h1` is `Warn`

AC3 — Old one-h1 config
  Given a stored config from before the split, with a `one-h1` block (such as "Allow several")
  When Headings runs
  Then the block is ignored, and there is no `one-h1` result

AC4 — Skipped level
  Given an `<h2>` followed by an `<h4>` in the content area
  When Headings runs
  Then `no-skipped-levels` is `Warn`

AC5 — Empty heading
  Given an `<h3>` holding only `&nbsp;`
  When Headings runs
  Then `not-empty` is `Fail`

AC6 — Fake heading
  Given a `<p>` whose only content is `<strong>Opening hours</strong>`
  When Headings runs
  Then `no-fake-headings` is `Warn`

AC7 — Long heading
  Given a heading of 121 characters and the default maximum of 120
  When Headings runs
  Then `heading-length` is `Warn`

**Sad path**

AC8 — Long bold paragraph is not a heading
  Given a `<p>` holding only `<strong>` text of 81 characters and the default maximum of 80
  When Headings runs
  Then `no-fake-headings` passes

AC9 — Skipped level outside the content area
  Given an `<h2>` then an `<h4>` in the footer only
  When Headings runs
  Then `no-skipped-levels` passes

---

## S8: Link text

As a **content editor**,
I want to be told when link text doesn't say where a link goes,
so that people can scan and use links without the words around them.

**Happy path**

AC1 — No text
  Given `<a href="/pricing/">` with no text, no `aria-label`, no `title` and no image
  When Link text runs
  Then `has-text` is `Fail`

AC2 — Image with alt counts as text
  Given a link whose only child is `<img alt="Pricing">`
  When Link text runs
  Then `has-text` passes

AC3 — Generic text
  Given link text "læs mere" on a `da-DK` page
  When Link text runs
  Then `not-generic` is `Warn`

AC4 — Bare URL
  Given link text "https://umbraco.com/pricing"
  When Link text runs
  Then `not-generic` is `Warn`

AC5 — Too long
  Given link text of 16 words and the default maximum of 15
  When Link text runs
  Then `not-too-long` is `Warn`

AC6 — Same text, different places
  Given two links with the text "Pricing" and "pricing" going to `/pricing/` and `/plans/`
  When Link text runs
  Then `same-text-same-place` is `Warn`

AC7 — Document type not named
  Given a link to `/media/x/report.pdf` with text "Annual report"
  When Link text runs
  Then `document-type-named` is `Warn`

AC8 — Not crawlable
  Given `<a href="#">Open</a>`
  When Link text runs
  Then `crawlable` is `Warn`

**Sad path**

AC9 — aria-label counts as text
  Given `<a href="/x/" aria-label="Read the pricing guide">more</a>`
  When Link text runs
  Then `not-generic` passes

AC10 — New window is off by default
  Given a new Link text check and a `target="_blank"` link with no hint
  When Link text runs
  Then there is no `new-window-announced` result

AC11 — New window switched on
  Given "New window announced" switched on and a `target="_blank"` link with no "new window" or "nyt vindue" in its text, `aria-label` or `title`
  When Link text runs
  Then `new-window-announced` is `Warn`

---

## S9: Search appearance

As a **content editor**,
I want to be told when the page's title or description will look wrong in search results,
so that people can tell from a search result what the page is about.

**Happy path**

AC1 — No title
  Given a page with an empty `<title>`
  When Search appearance runs
  Then `title-present` is `Fail`

AC2 — Boilerplate title
  Given a page titled "Forside" on a `da-DK` page
  When Search appearance runs
  Then `title-not-boilerplate` is `Warn`

AC3 — Title is only the site name
  Given a page whose title equals the site name
  When Search appearance runs
  Then `title-not-boilerplate` is `Warn`

AC4 — Long title
  Given a title of 61 characters after decoding `&amp;`, and the default maximum of 60
  When Search appearance runs
  Then `title-length` is `Warn`

AC5 — Repetitive title
  Given the title "Chairs, chairs and more chairs | Chairs"
  When Search appearance runs
  Then `title-not-repetitive` is `Warn`

AC6 — No description
  Given a page with no `<meta name="description">`
  When Search appearance runs
  Then `description-present` is `Warn`

AC7 — Short description
  Given a description of 69 characters and the default minimum of 70
  When Search appearance runs
  Then `description-length` is `Warn`

AC8 — Hidden from search
  Given `<meta name="robots" content="noindex">`
  When Search appearance runs
  Then `not-hidden` is `Fail`

AC9 — Old Expect noindex config
  Given a stored config from before "Expect noindex" was removed, and a `noindex` robots tag
  When Search appearance runs
  Then the stored `expectNoindex` key is ignored and `not-hidden` is `Fail`

AC10 — Canonical elsewhere
  Given `<link rel="canonical" href="https://example.com/other/">` on `/pricing/`
  When Search appearance runs
  Then `canonical-points-here` is `Warn`

AC11 — Length wording
  Given a `title-length` result
  When its message is read
  Then it says the title "may be cut off in search results" and doesn't mention ranking

**Sad path**

AC12 — Findings reach editors
  Given a `title-present` failure on a page whose `<title>` comes from the template
  When Search appearance runs
  Then the result is shown with fixer `Both`

AC13 — Canonical pointing here
  Given a canonical URL equal to the page's own URL
  When Search appearance runs
  Then `canonical-points-here` passes

---

## S10: Broken links

As a **content editor**,
I want to be told when something I linked to is gone, binned or unpublished,
so that visitors don't hit broken links.

**Happy path**

AC1 — Deleted target
  Given a Content Picker pointing at a deleted page
  When Broken links runs
  Then `target-exists` is `Fail`

AC2 — Trashed target
  Given a Multi URL Picker link to a page in the recycle bin
  When Broken links runs
  Then `target-not-trashed` is `Fail`

AC3 — Unpublished target
  Given a Rich Text local link to a page not published in `en-US`
  When Broken links runs for `en-US`
  Then `target-published` is `Warn`

AC4 — Deleted media
  Given a Media Picker pointing at deleted media
  When Broken links runs
  Then `target-exists` is `Fail`

AC5 — Inside a block
  Given a Multinode Treepicker inside a block, pointing at a deleted page
  When Broken links runs on the page
  Then the target has the block `path`

**Sad path**

AC6 — Scheduled to publish
  Given a link to a page scheduled to publish in `en-US`
  When Broken links runs for `en-US`
  Then `target-published` passes

AC7 — Custom picker ignored
  Given a property using a custom picker editor
  When Broken links runs
  Then that property is not checked

---

## S11: Leftover placeholder text

As a **content editor**,
I want to be told when dummy text is left in a field,
so that "lorem ipsum" never goes live.

**Happy path**

AC1 — Lorem ipsum
  Given a Textarea holding "Lorem ipsum dolor sit amet"
  When Leftover placeholder text runs
  Then `no-placeholder` is `Fail`

AC2 — Danish phrase
  Given a Text String holding "Indsæt tekst" on a `da-DK` item
  When Leftover placeholder text runs
  Then `no-placeholder` is `Fail`

AC3 — Bracket marker
  Given Rich Text holding "[insert quote here]"
  When Leftover placeholder text runs
  Then `no-placeholder` is `Fail`

**Sad path**

AC4 — Whole words only
  Given a Text String holding "TODOS list"
  When Leftover placeholder text runs
  Then `no-placeholder` passes

AC5 — Clean content
  Given an item with no placeholder phrases
  When Leftover placeholder text runs
  Then `no-placeholder` passes

---

## S12: Criterion results in the Checks view

As a **content editor**, and as a **site admin** using Show details,
I want each problem a topic finds listed as its own line,
so that I know exactly what to fix and where.

**Happy path**

AC1 — Summary row per problem
  Given an Images result with `alt-not-placeholder` `Warn` and every other criterion `Pass`
  When the summary is built
  Then it has one row keyed `<checkKey>:alt-not-placeholder`

AC2 — One place per target
  Given a criterion result with three targets
  When the summary is built
  Then its row has three places

AC3 — Element locator in places
  Given a target with an `element` locator
  When the summary is built
  Then its place carries that locator

AC4 — Show details: problem row
  Given an Images result with one `Warn` criterion
  When Show details opens
  Then a row reads "Images › Not placeholder text" with its place and message

AC5 — Show details: rolled-up row
  Given an Images result with 6 passing criteria
  When Show details opens
  Then one row reads "All 6 other criteria passed"

**Sad path**

AC6 — Passing criteria give no summary row
  Given a topic whose criteria all pass
  When the summary is built
  Then it has no row for that topic

AC7 — Non-topic check in Show details
  Given a Required property result
  When Show details opens
  Then it shows one row, as before

---

## S13: Old checks replaced

As a **site admin**,
I want the old Image alt text and H1 heading checks replaced by the new topics,
so that there's one way to check images and headings.

**Happy path**

AC1 — New topics listed
  Given the policy check picker
  When it opens
  Then Images, Headings, Link text, Search appearance, Broken links and Leftover placeholder text are listed

AC2 — Old checks gone
  Given the policy check picker
  When it opens
  Then "Image alt text" and "H1 heading" are not listed

AC3 — Demo content area
  Given a demo site made by `scripts/install-demo-site.sh`
  When its Home page renders
  Then the page body is inside `<main>`

AC4 — Demo Home renders
  Given a demo site made by `scripts/install-demo-site.sh`
  When its Home page is requested
  Then it returns 200

**Sad path**

AC5 — Stored config with an old alias
  Given a policy that still references `image-alt-text`
  When the item is checked
  Then that check is skipped as unknown, as for any missing check type

---

## S14: Fast enough to run on save

As a **content editor**,
I want checks to finish quickly,
so that saving and publishing don't feel slow.

**Happy path**

AC1 — One fetch per run
  Given four markup topics on one policy
  When the item is checked
  Then the page is fetched and parsed once

AC2 — Markup topic cost
  Given the demo Home page (19 blocks), already fetched
  When one markup topic runs
  Then it takes under 50 ms on a dev machine

AC3 — All six topics
  Given the demo Home page and all six topics on one policy
  When the item is checked
  Then the run takes under 2 s on a dev machine
