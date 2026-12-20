# Content Checks — Out-of-the-Box Check Suite (Proposal)

**Status:** Proposal, 14-12-2026. Nothing here is decided yet, and the checks are not built. Only Suggest a fix (§2.1) is. This is the research and a first cut at the standard suite of checks the package should ship. It exists so we design the whole suite at once, instead of adding markup checks one at a time and settling scope, settings and "who fixes it" separately for each.

**Part of:** [Overview](overview.md). Builds on [Market & Ecosystem Research](research.md) and [Markup-Based Checking](markup-checks-exploration.md). Three research passes ran in parallel (accessibility, SEO and metadata, editorial quality and competitor suites); their sources are listed in §9.

---

## 1. The short version

- **Ship about 20 checks, grouped by topic.** Each check is one topic (Headings, Links, Images…) and holds several small criteria, each with its own on/off setting. This matches how Siteimprove, Silktide and Acquia group their suites, and keeps policy setup a pick-from-a-list job.
- **Every criterion carries a "who fixes it" tag**: editor, template or both. Siteimprove does the same (its "responsibility" filter). This is how we stop blaming editors for template problems.
- **Fail only on clear criteria.** WCAG A/AA failures and unambiguous errors fail. axe-core "best practice" rules and every SEO length or word-count threshold only warn. Google says most popular SEO thresholds are not ranking rules (§7).
- **Prefer field data over HTML where we can.** Link targets, media file size, image dimensions, published cultures and redirects are all cheaper and more exact from Umbraco data than from fetching pages. Property checks are also `Free`, so they can block publish.
- **Markup checks see the whole page, then sort failures** into editor or template using the content area and field matching (§3.2).
- **Content, not templates (decided 14-12-2026).** We assume developers checked their templates before launch. Template-only criteria are not shipped, and template failures are hidden from editors. Browser-only checks (contrast, focus, Core Web Vitals) are out too; Accessibility Reporter and uAccessible already run axe-core for Umbraco.
- **Ship default AI rubrics** for the judgement calls criteria can't make (alt text meaning, link purpose, plain language). This closes finding K.

---

## 2. Standards we're measuring against

| Area | Baseline | Notes |
|---|---|---|
| Accessibility | **WCAG 2.2 A/AA** | The European Accessibility Act and the Web Accessibility Directive point to EN 301 549. V3.2.1 (WCAG 2.1 AA) is in force; V4.1.1 (WCAG 2.2 A/AA) was published 02-09-2026. **When V4.1.1 takes legal effect is unverified**: sources say 30-11-2026 or 16-12-2026. Needs a human check before we say anything about compliance. WCAG 2.2's new criteria are mostly template concerns, so targeting 2.2 costs little extra. |
| Authoring tools | **ATAG 2.0 Part B** | The W3C guidance for tools that help people write content. This package is exactly that. See §2.1. |
| SEO | **Google Search Central**, Bing where it differs | Plugin thresholds (Yoast, Rank Math) are display heuristics, not search-engine rules. |
| Readability | **LIX** for Danish and Nordic text, **Flesch** for English | Acquia picks the formula by language the same way. |

### 2.1 What ATAG 2.0 Part B expects of us

These map almost one-to-one onto features we have or plan:

| ATAG item | What it asks | Where it lands here |
|---|---|---|
| B.3.1.1 Checking assistance | Checks for any WCAG criterion authors can break | This suite |
| B.3.1.2 Help authors decide | Explain how to judge a flagged issue | `Warn` results and their messages |
| B.3.1.3 Help authors locate | Point at the content that caused it | The field/block deep link (open in [Management API & UI](management-api-ui-spec.md)) |
| B.3.2.1 Repair assistance | Suggest a fix | **Built.** Suggest a fix: an AI-written value for a field's open problems, re-checked, then applied to the open page only (unsaved, with Undo) |
| B.2.3.2 Automated text alternatives | Never use filenames or generic text; the author must accept, edit or reject | AI-suggested alt text must never be applied without the editor's OK |
| B.4.1.1 On by default | Checking is on out of the box | Ship a default policy that is active on install |
| B.4.1.3 Warn when turned off | Tell admins when accessibility checks are disabled | Small UI note when a policy drops them |

---

## 3. Cross-cutting decisions

These apply to every check, so they get settled once here.

### 3.1 Criteria inside checks, tagged by who fixes them

- A check is a topic. A criterion is one thing inside it ("no skipped heading levels").
- Each criterion has: an on/off setting, a default status, and a **fixer tag** (`Editor`, `Template`, `Both`).
- Each result names the criterion that produced it, so the message stays specific even though the check is broad.
- **One criterion result per criterion, with many places — agreed with the results redesign 14-12-2026.** "3 images have no description" is one criterion result pointing at 3 places, not 3 results. Editors get one row per problem type, not a flood of identical rows. The redesign keys its summary rows by check plus criterion, and its "same problem shows once" grouping holds.
- **Places point at the element, not just the field.** Today a place is a field path, so two images in one rich text field look the same. Wave 1 adds an optional element locator to a place (an additive JSON property, no database change). The redesign has agreed not to dedupe or key places by field path alone.
- The fixer tag lets the UI show editors only what they can act on.
- **Decided 14-12-2026: the suite is for content, not templates.** We assume developers ran their own template accessibility and SEO checks before launch. So we don't ship criteria whose only fixer is the template, and template failures found by content criteria are hidden from editors (§3.2). Criteria tagged `E/T` stay, because editors can cause them too.

- Each criterion declares a default fixer tag, and each criterion result can override it (a link criterion that finds a link in the template returns `Template`). See §3.2 and §8 question 3.

### 3.2 Scope and attribution for markup checks

From the earlier discussion, now backed by research:

- **Page-wide criteria always look at the whole page**: one H1, heading order, page language, title, canonical, hreflang, structured data.
- **Content criteria check the whole page, then sort each failure:**
  1. Inside the content area → editor.
  2. Outside the content area, but matches a value on this content item (a picked image, link or node) → editor.
  3. Anything else → template.
- **Content area, found automatically:** `<main>`, then `[role="main"]`. If neither exists there is no content area, and only elements that match a field count as the editor's (changed after the Wave 1 spike: treating the whole page as content would blame editors for every template problem). When no main area is found, that goes to the log only, like template failures, never to editors (agreed with the results redesign 14-12-2026).
- **Settings (site level, overridable per check):** an include selector (default `main`) and exclude selectors (default `header, footer, nav, [data-contentchecks-ignore]`).
- **Opt-out attribute:** `data-contentchecks-ignore` on any element skips it and its children. Silktide (`data-silktide="ignore"`) and Siteimprove (`SI-CONTENT-NO`) both ship this, so developers will expect it.
- **Template failures are dropped and logged — Decided 14-12-2026.** They never reach the result, the editor UI or the stored results, and they don't affect the check's status. They go to the Umbraco log at `Information` level as one entry per content item per run (not one per element), listing each failure's check, criterion and element location, plus the content key and culture. That keeps a template problem repeated on every page from flooding the log. Attribution still matters: without it, a template problem would land on the editor.

Siteimprove and Silktide skip header, footer and navigation automatically for readability. Acquia makes admins add CSS selector exclusions by hand. Ours sits between the two: automatic by default, overridable.

### 3.3 Status defaults

| Kind of criterion | Default |
|---|---|
| WCAG A/AA failure that's unambiguous (missing alt, empty link, invalid `lang`) | `Fail` |
| axe-core "best practice" (one H1, heading order, empty heading, redundant alt) | `Warn` |
| Any SEO length, count or word threshold | `Warn`, never `Fail` |
| Clear data errors (link to trashed content, placeholder text, invalid JSON-LD, CPR number) | `Fail` |
| AI judgement | `Warn` |

**Decided 14-12-2026:** more than one H1 **warns**; no H1 still fails. axe-core treats it as best practice, and Google says multiple H1s are fine for search. `H1HeadingCheck` as built still fails on more than one, Left as is on purpose: the Headings topic (§4.3, Wave 1) replaces it, so it isn't changed twice.

### 3.4 Language-aware word lists

Several criteria use phrase lists: generic link text, alt-text prefixes ("image of", "billede af"), placeholder text, banned terms. Lists are **per culture**. The check picks the list from the content's culture.

**Decided 14-12-2026 (revised the same day in the Wave 1 design): lists are files, not settings.**
- **Built-in lists are embedded files**, one per language. English and Danish ship first; new languages come by pull request.
- **A site can add its own file** per culture in a folder on disk, to add or remove phrases. No editing screen: a screen only for languages the package doesn't ship isn't worth it.
- **Picking a list:** full culture first, then the language (`da-DK`, then `da`), then that language's fallback language in Umbraco, then English.
- **Built-in lists update with the package;** a site file only adds or removes on top.
- More built-in languages can come later as contributions.

### 3.5 Where each check gets its data

| Source | Cost | When to use |
|---|---|---|
| Field data | `Free` | Anything Umbraco already knows: link targets, media metadata, cultures, dates, redirects, text in fields |
| Page HTML | `Metered` | Anything about the rendered result: headings, title, canonical, structured data, how the template outputs fields |
| Outside HTTP | `Metered`, slow | External link status only. Run in the background, never on publish |
| AI | `Metered`, not repeatable | Judgement calls only, via the rubric check |

Only `Free` checks block publish synchronously ([Triggers](triggers-spec.md)), so moving a criterion to field data where possible matters.

### 3.6 Site-wide checks are out of scope for now

Duplicate titles, duplicate descriptions, near-duplicate pages and orphan pages all need to know about the rest of the site. Our model checks one content item at a time.

**Decided 14-12-2026: in scope later, built on what Umbraco already has, not our own index.**
- **Duplicate titles and descriptions:** query Examine (Umbraco's search index) from the item being checked: "does another published page in this culture have this value?"
- **Orphan pages:** ask Umbraco's reference tracking whether anything links to this item.
- **Content shown from another page:** an article card on a listing whose problem belongs to the article. Wave 1 shows it on the listing as a suggestion only (never blocks). Later, trace it to its source page with reference tracking and report it there.
- **Near-duplicate body text:** likely out of reach without our own index. Revisit only if asked for.
- **Not verified yet:** whether the default indexes hold the right fields (SEO title and description are often custom properties), and whether reference tracking covers rich text links, pickers and blocks. Start with a small spike.
- Planned for Wave 4 (§6).

### 3.7 Topics collect items, criteria judge them — **Decided 14-12-2026**

Customers will have their own criteria for a topic ("every PDF link must point to our document library", "hero images must come from the Brand folder"). Writing a whole new check for that would mean redoing the hard parts and splitting the topic in two ("Links" and "Acme Links"). So every topic check is built in two layers:

- **The topic collects items once.** It fetches and parses the page (or reads the fields), applies scope (§3.2), works out attribution, picks the word list for the culture (§3.4), and builds a list of items. For Links, an item carries its text, URL, accessible name, whether it's in the content area, and the field it came from, if any.
- **Criteria judge items.** A criterion is a small class: "given these links, here is what's wrong." It declares its alias, name, settings, fixer tag and default status.
- **Criteria register into a topic** the same way checks register today (a collection builder). A customer's criterion appears in that topic's settings next to the built-in ones, with its own on/off switch.
- **The built-in criteria use the same mechanism.** Every criterion in §4 is one of these classes. That keeps them small and the extension point honest.

Sketch, not final:

```csharp
// The topic defines the item shape its criteria receive.
public sealed class ContentCheckLinkItem
{
    public required string Text { get; init; }
    public string? Href { get; init; }
    public bool InContentArea { get; init; }
    public ContentCheckFieldReference? SourceField { get; init; }   // when matched back to a field (§3.2)
    public required HtmlNode Node { get; init; }
}

public interface IContentCheckCriterion<TItem, TConfig>
{
    string Alias { get; }                       // unique within the topic; namespaced for third parties
    string Name { get; }
    ContentCheckFixer Fixer { get; }            // Editor / Template / Both
    ContentCheckStatus DefaultStatus { get; }
    IEnumerable<ContentCheckCriterionResult> Evaluate(IReadOnlyList<TItem> items, TConfig config, ContentCheckCriterionContext context);
}
```

**What this costs:**
- **Settings merge.** A topic's settings screen becomes its own settings plus every criterion's. Criterion aliases must be unique per topic, or saved settings clash. Third-party aliases need a prefix.
- **Item shapes become public API.** Once released, changing what a "link" or "image" carries is a breaking change under semver. Add properties freely; never remove or rename them within a major.
- **Cross-topic criteria don't fit.** A criterion about images inside links belongs to one topic and reads that topic's items only. If that becomes common, a topic could expose related items, but not in v1.
- **Status is the criterion's default, the admin's choice.** The topic rolls up its criterion results into one result, using the worst status, and lists each criterion result with its criterion.
- **Warn never blocks, whatever the requirement level.** The publish gate only considers `Fail` (or `NotEvaluated` set to fail closed), and even then only blocks when the Guard resolves `Block` for that user at the check's requirement level; Mandatory on its own blocks nothing. The results redesign now matches: Must fix = `Fail` on a Mandatory check; `Warn` on any check is a Suggestion (agreed 14-12-2026). So a Mandatory Headings topic can hold warn-level criteria like "more than one H1" without making them Must fix.
- **Results UI in Wave 1:** the redesign's "Show details" table needs a criterion column, and its tab badge will count one row per criterion. Both agreed as Wave 1 work, no redesign change now.

**Rollout:**
- Build Wave 1 topics this way from the start (§6).
- Keep `IContentCheckCriterion` and the item types **internal** until two or three topics have shipped and the item shapes have settled. Then make them public.
- The Pattern check (§4.20) stays the no-code option for admins. Criterion classes are the developer option. They don't overlap: Pattern is configured data, criteria are compiled code.

---

## 4. The proposed suite

Legend: **F** field data, **H** page HTML, **X** outside HTTP, **AI** rubric. Fixer: **E** editor, **T** template, **E/T** both. `Fail`/`Warn` are defaults; every criterion can be switched off.

### 4.1 Images (markup; replaces and extends `ImageAltTextCheck`)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Alt present | `<img>` without `alt` and without `role="presentation"`/`none` | E/T | Fail |
| Linked image has alt | Image is the only content of a link and has empty alt | E | Fail |
| Alt is not a filename | Alt equals the file name or ends in `.jpg`, `.png`… | E | Fail |
| Alt is not placeholder | "image", "photo", "billede", camera names like `DSC_1234` | E | Warn |
| No "image of" prefix | "image of", "picture of", "billede af" | E | Warn |
| Alt length | Under 10 or over 150 characters (settings) | E | Warn |
| Same alt repeated | Same alt on several different images | E | Warn |

`alt=""` on a decorative image is valid and passes. Sources: WCAG 1.1.1, axe `image-alt`, `image-redundant-alt`, ATAG B.2.3.2. WebAIM's 2026 scan found 10.8% of alt text was questionable ("image", a filename).

### 4.2 Media (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Picked media has alt | Media item's alt field is empty | E | Fail |
| Required media fields | Admin-chosen fields (credit, caption) are empty | E | Warn |
| File size | Over a limit (default 500 kB) | E | Warn |
| Image width | Over a limit (default 2560 px) | E | Warn |
| Filename quality | Camera patterns, GUIDs, `image1.jpg` | E | Warn (off by default) |
| Social image size | Media used for the share image is under 1200 px wide | E | Warn |

All from media data, no HTTP. Check the size Umbraco actually serves where cropping or resizing applies.

### 4.3 Headings (markup; replaces `H1HeadingCheck`)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| One H1 | Zero H1s; more than one (setting) | E/T | Fail on none, Warn on many |
| No skipped levels | e.g. H2 followed by H4 | E/T | Warn |
| No empty headings | Heading with only whitespace or `&nbsp;` | E | Fail |
| No fake headings | A short paragraph that is all bold | E | Warn |
| Heading length | Heading over N characters (likely a paragraph) | E | Warn |

Frame all of these as accessibility and structure, not SEO. Google says heading order and count don't matter for ranking. Sources: WCAG 1.3.1, 2.4.6; axe `heading-order`, `page-has-heading-one`, `empty-heading`. WebAIM: skipped levels on 41.8% of home pages.

### 4.4 Links (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Link has text | Empty `<a href>`; icon-only link with no label | E/T | Fail |
| Not generic | "click here", "read more", "læs mere", "klik her", bare URLs | E | Warn |
| Not too long | Link text over N words (default 15) | E | Warn |
| Same text, same place | Identical link text going to different URLs | E | Warn |
| Document links say what they are | Links to `.pdf`, `.docx`… that don't name the type | E | Warn |
| New window is announced | `target="_blank"` without saying so | E/T | Warn (off by default) |
| Crawlable | `href="#"`, `javascript:`, or no `href` | E/T | Warn |
| Has an internal link | No links to other pages in the content area | E | Warn (off by default) |

`aria-label` counts as link text. Sources: WCAG 2.4.4, 4.1.2; axe `link-name`; Google's link guidance marks generic and very long text as bad.

### 4.5 Link targets (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Target exists | Picker or rich-text link to content or media that no longer exists | E | Fail |
| Target not trashed | Target is in the recycle bin | E | Fail |
| Target published | Target is unpublished (scheduled publish counts as fine) | E | Warn |
| Target not redirected | Link goes to a URL Umbraco now redirects | E | Warn |

This is the internal half of "broken links", done exactly and for free from Umbraco data.

### 4.6 External links (outside HTTP, background only)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| External link works | 4xx, 5xx or timeout | E | Warn |

Settings: timeout, cache time, ignored domains. Treat 403 and 429 as "unknown", not broken; many servers block bots or reject `HEAD`. Off by default. Never runs on publish.

### 4.7 Language (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Valid language of parts | `lang` on an element in content is not a valid code | E | Fail |

WCAG 3.1.2. Missing `lang` on a foreign-language passage is an AI rubric (§5). Page-level `<html lang>` (WCAG 3.1.1) is a template criterion, so it's dropped (§3.1). Small enough that it may fold into another check.

### 4.8 Readability (property, page as fallback)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Readability score | LIX above a limit (default 40) or Flesch below a limit (default 60), formula picked by culture | E | Warn |
| Long sentences | Share of sentences over N words (default 25) | E | Warn |
| Long paragraphs | Paragraphs over N words (default 120) | E | Warn |

Skip texts under about 100 words; the formulas are unreliable on short text. Readability is WCAG 3.1.5 (AAA), so it's advice, never a fail. The UK Government Digital Service says scores help triage but don't show how to improve. LIX 40 is "medium for adults" (lex.dk); we did not find official Danish public-sector bands.

**Where it reads text — Decided 14-12-2026: fields first, page as fallback.**
- **Fields:** a setting lists the text and rich text fields to read. Rich text is stripped to plain text first. Text inside blocks is reached through the normal element cascade ([Policy Resolution](policy-resolution-spec.md)).
- **Page fallback:** when no fields are chosen, read the page's content area (§3.2), with the usual header, footer and navigation exclusions.
- **To settle when building:** a check type's cost is fixed today (`Free` or `Metered`), but this check is `Free` on fields and `Metered` on the page. Either cost becomes something the configured check can report, or the page fallback is a separate check type. The first keeps one "Readability" for admins; the second needs no contract change.

### 4.9 Placeholder text (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| No placeholder text | `lorem ipsum`, `TODO`, `TBD`, `XXX`, `[insert …]` | E | Fail |

Pattern list is editable. Acquia ships the same rule.

### 4.10 Personal data and secrets (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| CPR numbers | `DDMMYY-NNNN` with a valid date | E | Fail |
| Payment card numbers | 13–19 digits passing the Luhn check | E | Fail |
| Secrets | API keys and tokens by known patterns | E/T | Fail |
| Email addresses | Emails in text (allowlist, e.g. `info@`) | E | Warn (off by default) |
| Phone numbers | Danish and international formats (allowlist) | E | Warn (off by default) |

GDPR makes this worth shipping in a Danish/EU context. Don't use the CPR modulus-11 check; numbers issued since 2007 don't always pass it. Expect false positives and say so in the message.

### 4.11 Terms (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Banned terms | Words or phrases from a list, with suggested replacements | E | Warn |
| Required terms | A phrase that must appear | E | Warn |
| Brand spelling | Brand name written the wrong way | E | Warn |

Lists per culture, with case-sensitive and whole-word settings. Ships empty. Same idea as Preflight's word lists and Acquia's brand policies. Spelling and grammar checking stay out: they need dictionaries or an outside service, and grammar suits AI better.

### 4.12 Tables, lists and formatting (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Tables have headers | Table with more than one row and no `<th>` | E | Fail |
| No empty header cells | `<th>` with no text | E | Fail |
| Caption | Table with no `<caption>` | E | Warn (off by default) |
| Real lists | `<li>` outside a list | E | Fail |
| No fake lists | Paragraphs starting "- ", "•" or "1." | E | Warn |
| No inline colour | Inline `style="color:…"` in content (contrast risk, WCAG 1.4.3) | E | Warn |

Mostly caused by pasting from Word into the rich text editor. Sources: WCAG 1.3.1; axe `th-has-data-cells`, `empty-table-header`, `list`, `listitem`.

### 4.13 Media and embeds (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Embeds have a title | `<iframe>` with no `title` | E/T | Fail |
| Video has captions | `<video>` with no captions track | E | Fail |
| Confirm embed captions | YouTube/Vimeo embed (we can't see captions) | E | Warn |
| No autoplay with sound | `autoplay` without `muted`; `autoplay=1` in embed URLs | E/T | Warn |
| Embed count | More than N embeds (default 3) | E | Warn |

Sources: WCAG 1.2.2, 1.4.2, 4.1.2; axe `frame-title`, `video-caption`. We could not confirm a way to detect YouTube or Vimeo captions from the HTML.

### 4.14 Search appearance (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Title present | No `<title>` or an empty one | E/T | Fail |
| Title not boilerplate | Only the site name, "Home", "Untitled" | E/T | Warn |
| Title length | Over N characters (default 60): "may be cut off in results" | E | Warn |
| Title not repetitive | Same word repeated | E | Warn |
| Description present | No meta description | E/T | Warn |
| Description length | Outside N–M characters (default 70–160) | E | Warn |
| Not accidentally hidden | `noindex` (or `none`) when the policy doesn't expect it | E/T | Fail |
| Canonical points here | Canonical points to another URL | E/T | Warn |

Count decoded text, not HTML-encoded text (an old SEO Checker bug). The "expect noindex" setting lets a landing-page policy allow it.

### 4.15 Social sharing (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Open Graph basics | Missing `og:title`, `og:type`, `og:image`, `og:url` (choose which) | E/T | Warn |
| Share image has alt | `og:image` without `og:image:alt` | E/T | Warn |

Image size lives in §4.2.

### 4.16 Structured data (markup)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| JSON-LD parses | Invalid JSON in `application/ld+json` | E/T | Fail |
| Required properties | Missing required properties for the declared type | E/T | Fail |
| Recommended properties | Missing recommended properties | E/T | Warn |

Ship a small table of types only: Article, Organization, BreadcrumbList, Event, FAQPage, Product. Keeping a full table up to date is costly.

### 4.17 Multilingual (markup + property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| hreflang complete | Set doesn't match the item's published cultures | E/T | Warn |

Compares against Umbraco's culture data, so no extra page fetches. Unpublishing one culture is how editors usually break this.

### 4.18 Freshness (property)

| Criterion | Detects | Fixer | Default |
|---|---|---|---|
| Review date | A chosen review-date field is in the past | E | Warn |
| Last updated | Not updated in N months (default 12) | E | Warn (off by default) |

### 4.19 Developer and template — **not shipped (decided 14-12-2026)**

We assume developers check their templates before launch (§3.1). Template-only criteria researched and left out: ARIA validity, form field labels, image and iframe sizes, lazy-loaded first image, `srcset`, meta keywords, viewport, page `<html lang>`, canonical shape, hreflang code validity. Sites that want these can use an axe-based package (Accessibility Reporter, uAccessible), which covers them better with a real browser.

One editor-caused criterion from this group moves to §4.12: inline text colour pasted into the rich text editor.

### 4.20 Pattern check (markup + property; the "custom check" escape hatch)

The answer to the earlier "raw selector check" question. One check, configured by an admin:

- **Match on:** field text, page text, CSS selector or regex.
- **Mode:** must exist, must not exist, or count within a range.
- **Message:** what the editor sees when it fails.
- **Fixer tag:** chosen by the admin.

Acquia's policy engine is built this way, and most of its ready-made library (lorem ipsum, long paragraphs, card numbers, brand spelling) is a preset of it. Siteimprove only lets its support team write regex rules, which suggests few customers write their own. So: **build it late, as the escape hatch, not as the main way to get checks.** CSS selectors would need a new library alongside HtmlAgilityPack (it only does XPath).

---

## 5. Default AI rubrics (closes finding K)

Shipped as ready-made rubric templates for `RubricContentCheck`. These cover what criteria can't judge.

| Rubric | Judges | Source |
|---|---|---|
| Link purpose in context | Whether link text makes sense where it sits | WCAG 2.4.4 |
| Headings describe their sections | | WCAG 2.4.6 |
| Plain language | Jargon, clarity, audience fit | WCAG 3.1.5, plain-language guidance |
| No sensory-only instructions | "click the green button", "see the box on the right" | WCAG 1.3.3, 1.4.1 |
| Foreign passages marked | Text in another language without `lang` | WCAG 3.1.2 |
| Translated properly | Danish page still has English title, description or slug | Google URL and image guidance |
| Title, H1 and description agree | | Bing guidance |
| Answers on its own | Self-contained answers, not hidden in tabs, not only in a PDF | Microsoft/Bing AI search guidance (a vendor blog, not formal docs) |
| Structured data matches the page | Marked-up values are visible on the page | Google structured data policies |

**Later: "Alt text describes the image."** Judges whether alt fits the image, whether "decorative" is right, and whether a complex image (a chart) needs a longer description (WCAG 1.1.1). Left out of the first set on 14-12-2026 because it needs the model to see the image. Checked against Umbraco.AI `v18/dev` (`1750d74c8`, 30-11-2026): the Decision API our rubric check uses takes text only (`AIDecisionRequest` has a text `State` and text questions; context items are text). Umbraco.AI's chat path does take images (`DataContent`). Pick this up once the Decision API accepts images, or build it on the chat path if that comes first.

---

## 6. Suggested build order

| Wave | Checks | Why first |
|---|---|---|
| 1 | Topic and criterion layers (§3.7), scope and attribution (§3.2), fixer tags (§3.1), Images, Headings, Links, Link targets, Placeholder text, Search appearance | Highest real-world failure rates (WebAIM), editor-fixable, cheap. Proves the cross-cutting pieces |
| 2 | Media, Language, Tables and lists, Media and embeds, Personal data, Readability, default AI rubrics | Fills out accessibility; adds GDPR and plain-language value |
| 3 | Terms, Social sharing, Structured data, Multilingual, Freshness | Useful, narrower audiences |
| 4 | External links, Pattern check, site-wide checks (spike Examine and reference tracking first, §3.6) | Needs background work or a spike first |

---

## 7. Myths we won't ship as criteria

From Google's own guidance. Where a plugin uses one of these, we either warn with an honest message or leave it out.

- **Title must be under 60 characters.** No limit. Google only shortens it for display. We warn "may be cut off".
- **Meta description must be 150–160 characters, or affects ranking.** No limit, and Google often writes its own.
- **Pages need 300, 600 or 1,000 words.** Google: length alone doesn't matter. No thin-content word count check.
- **Keyword density, keyword in slug or first paragraph.** Not used. Stuffing is spam.
- **Multiple H1s or out-of-order headings hurt SEO.** They don't. They're accessibility warnings only.
- **Meta keywords help.** Ignored.
- **Duplicate content penalty.** None. It's only inefficient.
- **Google uses `lang` or hreflang to detect language.** It doesn't. `lang` still matters for accessibility.
- **You need `llms.txt` or special markup for AI search.** Google says it neither helps nor harms.
- **"Power words", numbers in titles, required outbound links.** Plugin habits with no search-engine source.

---

## 8. Open questions

1. ~~**Developer policy (§4.19)**~~ **Decided 14-12-2026:** not shipped. The suite t7. ~~**Vision model for the alt text rubric (§5)**~~ **Decided 14-12-2026:** left out for now; see §5's "Later" note.rion finding a template link). Likely settled; confirm when building.
4. ~~**Multiple H1s (§3.3)**~~ **Decided 14-12-2026:** `Warn`. No H1 still fails.
5. ~~**Site index (§3.6)**~~ **Decided 14-12-2026:** yes, later, using Examine and reference tracking instead of our own index. Needs a spike first.
6. ~~**Word lists (§3.4)**~~ **Decided 14-12-2026:** English and Danish; other cultures fall back to English plus admin additions.
7. **Vision model for the alt text rubric (§5):** does Umbraco.AI's Decision API accept images? **Checked 14-12-2026 against Umbraco.AI `v18/dev` (`1750d74c8`, 30-11-2026): no.** `AIDecisionRequest` carries only a text `State` and text questions, and context items are text too. Umbraco.AI's chat path does handle images (`DataContent`, via `AIRuntimeContext` multimodal contents). Still open: build this rubric on the chat path, or add image input to the Decision API first.
8. **EN 301 549 V4.1.1 legal-effect date (§2):** needs checking by a person before we mention it in docs or marketing.

---

## 9. Sources

**Accessibility**
- WCAG 2.2: https://www.w3.org/TR/WCAG22/
- ATAG 2.0: https://www.w3.org/TR/ATAG20/
- axe-core rule list: https://github.com/dequelabs/axe-core/blob/develop/doc/rule-descriptions.md
- WebAIM Million 2026: https://webaim.org/projects/million/
- EN 301 549 V4.1.1: https://nda.ie/news/en301549-published, https://www.dwt.com/insights/2026/09/european-accessibility-act-ict-standards-update, https://digst.dk/media/2rxmaqoi/webtilgaengelighedslovens-krav-digitaliseringsstyrelsen.pdf
- Siteimprove responsibility filters: https://help.siteimprove.com/support/solutions/articles/80000448547-accessibility-nextgen-working-with-issue-filters
- Accessibility Reporter: https://github.com/mattbegent/umbraco-accessibility-reporter
- uAccessible: https://packages.nuget.org/packages/Umbraco.Community.uAccessible
- DigitalWonderlab.AccessibilityToolkit: https://www.nuget.org/packages/DigitalWonderlab.AccessibilityToolkit

**SEO**
- Title links: https://developers.google.com/search/docs/appearance/title-link
- Snippets and meta descriptions: https://developers.google.com/search/docs/appearance/snippet
- SEO starter guide: https://developers.google.com/search/docs/fundamentals/seo-starter-guide
- Helpful content: https://developers.google.com/search/docs/fundamentals/creating-helpful-content
- Robots meta: https://developers.google.com/search/docs/crawling-indexing/robots-meta-tag
- Canonicals: https://developers.google.com/search/docs/crawling-indexing/consolidate-duplicate-urls
- hreflang: https://developers.google.com/search/docs/specialty/international/localized-versions
- Structured data policies: https://developers.google.com/search/docs/appearance/structured-data/sd-policies
- Images: https://developers.google.com/search/docs/appearance/google-images
- Links: https://developers.google.com/search/docs/crawling-indexing/links-crawlable
- URL structure: https://developers.google.com/search/docs/crawling-indexing/url-structure
- AI features: https://developers.google.com/search/docs/appearance/ai-features
- Open Graph: https://ogp.me/
- Microsoft on AI search answers: https://about.ads.microsoft.com/en/blog/post/october-2025/optimizing-your-content-for-inclusion-in-ai-search-answers
- Multiple H1s: https://searchengineland.com/multiple-h1s-wont-get-in-the-way-of-your-seo-google-says-322909
- Yoast assessments: https://yoast.com/wordpress/plugins/seo/assessments-overview/
- Rank Math tests: https://rankmath.com/kb/score-100-in-tests/
- SeoToolkit: https://github.com/patrickdemooij9/SeoToolkit.Umbraco

**Editorial and competitors**
- Silktide content module: https://help.silktide.com/en/articles/8013388-what-does-the-content-module-test-for
- Silktide region exclusion: https://help.silktide.com/en/articles/8012009-how-to-exclude-a-region-of-a-page-from-being-tested
- Acquia readability: https://docs.acquia.com/acquia-optimize/readability
- Acquia exclusions: https://docs.acquia.com/web-governance/how-create-source-code-exclusion
- Acquia custom and ready-made policies: https://docs.acquia.com/web-governance/create-custom-policy, https://docs.acquia.com/web-governance/pre-made-policies
- Siteimprove regex policies (search excerpt only; help centre blocked fetches): https://help.siteimprove.com/support/solutions/articles/80000448373-can-i-use-regular-expression-to-create-policy-rules-
- Preflight plugins: https://github.com/nathanwoulfe/Preflight/tree/v13/dev/src/Preflight/Plugins
- LIX: https://lex.dk/lix
- GDS on readability tools: https://designnotes.blog.gov.uk/2022/11/21/what-do-robots-know-about-good-content/
- CPR numbers: https://en.wikipedia.org/wiki/Personal_identification_number_(Denmark)
- Sanity validation: https://www.sanity.io/docs/studio/validation
- Contentful validations: https://contentful.com/help/available-validations
