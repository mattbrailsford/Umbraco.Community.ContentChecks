# Architecture: Out-of-the-box checks, Wave 1

Each Wave 1 check is an ordinary check type (a "topic") whose work is split in two: the topic collects items once (links, images, headings, field values), and small discovered criterion classes judge them. The topic drops template problems to the log, takes the worst status, and returns one result carrying a list of criterion results. Nothing about running, storing or resolving checks changes.

![Main flow](./diagrams/main-flow.svg)

> [!IMPORTANT]
> **4 guesses need your OK.**
>
> 1. **Property topics read nested blocks themselves** when they run on the page (root), and only their own element when they run on a cascaded element. So one policy on a page type covers its blocks, as editors expect.\
>    *If not:* admins must add policies to every element type to check block content, which most won't.
> 2. **`IContentCheckSnapshot` gets a way to list its property values** (alias, editor alias, raw value). Today it can only get a value by alias, which isn't enough to find every link or text field.\
>    *If not:* property topics need the admin to list every field alias in settings.
> 3. **Built-in criteria are registered explicitly** in `AddContentChecks` as well as being discoverable, because `TypeLoader` discovery of `internal` classes wasn't checked.\
>    *If not:* discovery alone, once confirmed it finds internal types.
> 4. **Site phrase files are read once at startup** from a folder set in `appsettings.json` (default `config/content-checks`). Changing them needs a restart.\
>    *If not:* add a file watcher, which buys little for files that change a few times a year.

## Decisions
- **A topic is a normal check type**, not one check type per criterion. One "Link text" entry in the policy picker, one page fetch, one settings modal.
- **Criteria can share a settings box**, not one box each. `[ContentCheckCriterion]` takes an optional `Group` alias, unique within the topic. Its fields use the existing field `Group` mechanism, so the heading comes from the translation key `#ccFieldGroups_<group>Label`. Criterion settings never share the General box: a criterion with no group goes in a default `criteria` group, headed "Criteria", placed right after General. Built-in groups for Images: none (Alt text present, Linked image alt) and `altTextQuality`. One box per criterion made a seven-box modal.
- **Criteria are discovered classes** marked `[ContentCheckCriterion(topicAlias, alias, name)]`, registered by a collection builder per the existing pattern. Built-in criteria use it. The interface is `internal` until two or three topics have shipped, then made public.
- **Criterion settings are nested** under `criteria.<criterionAlias>` in the check's existing config, not flat keys: each block binds straight to the criterion's typed config class, and the data matches the result's nested `criteria`. Schema field keys are dotted paths (`criteria.alt-length.min`), which `cc-model-editor` reads and writes into the nested object. Shape: SPEC R6.
- **Topics own collection; criteria own judgement.** A criterion receives the topic's items, its own settings and a context (culture, phrase lists), and returns criterion results. It never fetches, parses or reads content.
- **One criterion result per criterion, many places** (agreed with `checks-results-redesign`). "3 images have no description" is one criterion result with three places.
- **Criterion results live inside `ContentCheckResult`** as an optional `Criteria` list, stored in the existing result JSON. No migration. Topic `Status` = worst of its criterion results.
- **Fixer tag** (`Editor`, `Template`, `Both`) is declared by each criterion and can be overridden per criterion result. The topic base drops `Template` results before returning and logs them: one `Information` entry per content item per run.
- **Places gain an element locator and a block path.** `ContentCheckTarget` gets an optional `Path` (the same block steps the stored result uses) and `Element` (a short locator plus a snippet, such as `img[src="/media/…/hero.jpg"]`). Additive JSON; places stay distinct per element, never keyed by field alone.
- **Markup topics share one page model per run**, built lazily like the parsed document today: content area node, every link, image and heading with its position, and attribution to fields.
- **Content area:** `<main>`, else `[role="main"]`; when neither exists there is no content area (see "Attribution", step 5), never the whole page. Exclusions: `header, footer, nav, [data-contentchecks-ignore]`. Page-wide criteria (one H1, title, description, noindex) ignore it.
- **Phrase lists are embedded JSON files**, one per language (`en`, `da`), plus optional site files of the same shape that add or remove phrases. Lookup order: full culture (`da-DK`), language (`da`), the Umbraco language's `FallbackIsoCode` chain, then `en`. No editing screen.
- **Delete `ImageAltTextCheck` and `H1HeadingCheck`.** Images and Headings replace them. Aliases change (`images`, `headings`); nothing is released.
- **Builds after `checks-results-redesign` merges**, using its `Instruction` field, row keys and places.
- **Not built in Wave 1:** the "Target not redirected" criterion (links by key never redirect; typed URLs are rare) and the "Has an internal link" criterion (off by default in the proposal anyway). Both move to a later wave.

## Attribution

Proven by a spike on the demo site (14-12-2026, 17 pages): images in fields matched 20 of 20, links and headings in fields matched reliably, nested Block List items matched with their block path. URL matching alone wrongly blamed editors for nav and footer links that share a URL with a link in the content, so position comes first and matching second.

How a problem element in the page is sorted, before it reaches a criterion result:

1. **Find the content area** (`<main>`, else `[role="main"]`, minus `header`, `footer`, `nav` and `[data-contentchecks-ignore]`).
2. **Match content-area elements first.** Each matched field occurrence is used up, so it can't match again.
3. **Then match elements outside the content area** against the field occurrences left over. A match → `Editor`, with that field as its place (for example Home's footer social links, which are fields on Home). No match → `Template`.
4. **Inside the content area, unmatched** → `Editor`, with no field named. This is usually content shown from another page (an article card on a listing). Its status is capped at `Warn`, so it never blocks publishing, and its message says it comes from another page. Tracing it to the source page waits for the site-wide work.
5. **No content area found** → step 2 is skipped: only elements that match a field are `Editor`; the rest are `Template`. One log line says no content area was found. Treating the whole page as content would blame editors for every template problem.

When one element matches several fields (the same image in a Rich Text field and an image block), every candidate becomes its own place.

Matching, per item kind:
- **Images:** `src` with entities decoded and the query string removed, against media URLs resolved with `IPublishedUrlProvider.GetMediaUrl(key)` for Media Picker values and Rich Text images. Rendered images carry no media key; Rich Text loses `data-udi`.
- **Links:** `href` (entities decoded) against URLs resolved for picked content, Multi URL Picker links and Rich Text local links. Rendered links lose `{localLink:…}` and `type`, so the field reader resolves stored keys to URLs itself.
- **Headings:** text with whitespace and non-breaking spaces collapsed, against Rich Text text (entities decoded) and Text String values (not decoded: they render escaped). The node name is a source too, since templates often use it for the H1.
- **Draft values:** matching reads the saved (draft) values, because the page is fetched in preview.

Known gaps, accepted for Wave 1:
- Blocks inside a Rich Text field aren't walked (no element source for them yet).
- CSS `background-image` isn't an image to these checks.
- Never-published pages have no URL to fetch; markup topics return `NotEvaluated`, as today.

**Later:** a render hook that marks editor content in the HTML (for example a `data-cc-field` attribute on Rich Text and block output) would replace matching with certainty. Out of scope for Wave 1.

## What changes

**Core** (`src/Umbraco.Community.ContentChecks.Core`)

```text
Checks/
  ContentCheckResult.cs                 # add Criteria (list, optional)
  ContentCheckTarget.cs                 # add Path, Element (optional)
  ContentCheckCriterionResult.cs        # new: alias, name, status, message, instruction, fixer, targets
  ContentCheckFixer.cs                  # new enum: Editor, Template, Both
  IContentCheckSnapshot.cs              # add property listing (guess 2)
  ContentCheckSnapshot.cs               # implement it
Criteria/
  IContentCheckCriterion.cs             # internal: alias, name, topic, fixer, default status, config type
  ContentCheckCriterionAttribute.cs
  ContentCheckCriterionBase.cs          # typed items + typed config
  ContentCheckCriterionCollection(Builder).cs
  ContentCheckCriterionContext.cs       # culture, phrase lists, logger scope
Topics/
  TopicContentCheckBase.cs              # collect → run criteria → drop/log Template → merge
  TopicConfigSchema.cs                  # merges criteria fields into the topic schema, dotted keys
  Images/  ImagesCheck.cs, ImageItem.cs, criteria/*.cs
  Headings/ HeadingsCheck.cs, HeadingItem.cs, criteria/*.cs
  Links/   LinksCheck.cs, LinkItem.cs, criteria/*.cs
  SearchAppearance/ SearchAppearanceCheck.cs, PageHeadItem.cs, criteria/*.cs
  LinkTargets/ LinkTargetsCheck.cs, LinkTargetItem.cs, criteria/*.cs
  PlaceholderText/ PlaceholderTextCheck.cs, TextItem.cs, criteria/*.cs
Markup/
  ContentCheckPageModel.cs              # content area, items, attribution; built once per run
  ContentCheckAttributionIndex.cs       # field and block values → URLs, keys, text
  ContentCheckMarkupContext.cs          # add lazy PageModel
  Checks/ImageAltTextCheck.cs           # delete
  Checks/H1HeadingCheck.cs              # delete
Fields/
  ContentCheckFieldReader.cs            # walks root + nested blocks via element sources
  ContentCheckLinkValueParser.cs        # picker, URL picker and Rich Text link values → keys/URLs
PhraseLists/
  IContentCheckPhraseLists.cs           # Get(listName, culture)
  ContentCheckPhraseLists.cs            # embedded + site files, fallback chain
  ContentCheckPhraseListOptions.cs      # site folder path
Resources/en.json, Resources/da.json    # embedded phrase lists
Configuration/ContentChecksBuilderExtensions.cs   # register criteria, phrase lists, options
```

**Server** (`src/Umbraco.Community.ContentChecks.Web`)

```text
Api/Management/CheckResults/Models/…    # criteria list and target path/element in responses
Api/Management/CheckSummary/…           # (from the redesign) rows keyed check + criterion
```

**Backoffice** (`src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src`)

```text
api/                                    # regenerated client
document-checks/…details…               # Show details: criterion column (SPEC)
```

**Demo site**
- Demo layout: wrap the page body in `<main>`, so attribution has a content area. Done by a startup seed that edits Clean's `master` template once its migration has run (the file doesn't exist before first start). No `faqRow` view is needed: Clean 8.0.2 has no such block, and Home returns 200.

- **Logging:** template results and "no content area found" go to `ILogger` at `Information`, one entry per item per run.
- **Cache:** none new. Phrase lists are loaded once per app start.

Not touched: database (no new tables or columns), Deploy (criteria settings travel inside the policy's existing config JSON), notifications (report notifications carry the result as before), search index, Guard and the publish gate (they read topic `Status`, unchanged).
