# Architecture: Suggest a fix

The Checks tab sends the open page's value for one top-level field to a new endpoint. A
Core service finds the target field's open problems, asks a writer in the AI project for a
new value, and re-checks it in memory before returning it. Apply uses Umbraco.AI's own tools,
the ones the Copilot sidebar uses, to put the value into the open page. Nothing is stored.

![Suggestion flow](./diagrams/suggest-flow.svg)

## Decisions

- **The endpoint lives in the Web project; the AI call lives in the AI project**, behind
  `IContentCheckSuggestionWriter` in Core. Web keeps its auth, OpenAPI document and generated
  client. With no writer registered, no place offers a suggestion. The AI project doesn't
  reference Web, and still doesn't need to.
- **The client sends the field's value from the open page**, not the saved value. The
  suggestion fixes what the editor sees now, unsaved edits included.
- **The server finds the open problems itself**, never from the client. When the sent value
  equals the saved one, it uses the stored results. Otherwise it runs the field's checks on
  the sent value first. A field with no open problems returns "nothing to fix".
- **Checks run in memory with no side effects.** Snapshots built with an override report
  `ContentStamp = null`, which already turns the result cache off. A new internal
  flag on `ContentCheckRunRequest` skips `ContentCheckReportCompletedNotification`, so a
  trial value never looks like a real report to Automate or other listeners. Nothing is
  stored.
- **Nested values are placed by Umbraco.AI's `IAIPropertyValueDispatcher`**, the server half
  of the Copilot's edit tools. Given a top-level value, a path of property aliases and block
  keys, and `SetValue`, it returns the new top-level value, block and rich text handling
  included. The writer seam exposes it to Core as `PlaceAsync`, because Core can't reference
  Umbraco.AI. We write no block JSON code of our own, on either side. Public and the same in
  Umbraco.AI 18.9 and 18.10.
- **The re-check replaces one top-level value and resolves the page again.** Resolution gains
  an internal overload that takes the override; the page's snapshot and every block snapshot
  cascaded from it then see the new value. One override point covers a field on the page, a
  field in a block, and a page-level topic check that reads into blocks.
- **The writer uses `IAIChatService.GetChatResponseAsync` with `AIChatBuilder`**, not the
  obsolete profile-id overload (removed in Umbraco.AI 19). It sets
  `WithAlias("content-check-suggest-fix")`, `WithProfile(...)` and
  `WithOutputSchema(AIOutputSchema.FromType<SuggestionReply>())`, and reads the reply with
  `TryGetResult<T>`. The alias gives Umbraco.AI's usage analytics and audit log their own
  feature name for free.
- **Rich text goes through Umbraco.AI's `RichTextSimplifiedPropertyValueTransformer`.** The
  AI writes plain HTML markup; `TransformToWriteValueAsync` turns it back into
  `{ markup, blocks }` and keeps the existing blocks. We don't parse `umb-rte-block` tags
  ourselves.
- **Field limits come from the CMS's value schema**: `IPropertyEditorSchemaService` gives
  Textbox and Textarea their `maxLength`. The limit is sent to the AI and checked again on
  the server. A value over it counts as failing.
- **Apply goes through Umbraco.AI's frontend, the same two steps as the Copilot's set-value
  tool.** It reads the top-level value fresh at the moment of Apply, places the field's
  value in it with `PropertyValueOperationsService` (the dispatcher's endpoint, needs only
  backoffice access), then stages it with `UaiDocumentAdapter.applyValueChange`. The adapter
  refuses a field the editor can't edit (such as a shared field for a user limited to one
  language), prepares the value for its editor, and calls `setPropertyValue`. Placing on the
  fresh value means other unsaved edits in the same block list survive. The block editors
  and Tiptap pick up the change live (proven on the demo site, see the probe line below).
- **Permission is Update on the page**, checked in the action with
  `ContentChecksRunAccess.CanStartAsync`, the same rule as starting a check. The request body
  carries the content key, so a route-value policy can't see it.
- **The rate limit is in memory, per server**, keyed by user. On a load-balanced site each
  server counts on its own. Umbraco.AI has no limiter of its own to reuse.
- **The writer's profile is `ContentChecks:Suggestions:Profile` in `appsettings.json`, and
  falls back to Umbraco.AI's default chat profile.** Without the setting, the writer builds
  the call without `WithProfile`, which Umbraco.AI resolves to its default Chat profile.
  Suggestions are off only when neither exists. Rejected: a backoffice settings screen, which
  would need a table and a migration for one value.
- **The re-check runs every Free check on the field, plus the Metered checks (such as
  rubrics) that were failing on it.** A rubric that already passed on the field is not run
  again, to keep each try to the AI calls it needs.
- **Page-HTML checks (such as image alt text) are not re-checked.** They can't judge a value
  that isn't saved. Their problems still go to the AI, and the modal says they will be
  checked after Save.
- **The AI gets the page name, the field's name and current value, its open problems, its
  limits, and the other text fields of the same page or block.** Only the other text, under
  "Other text on the page:", is cut to 4,000 characters. Enough context for a good value, with
  a cap on how much page text reaches the provider.
- **A problem from a check that states what it requires carries that too.** An AI rubric check
  puts its rubric in the result's guidance, and the prompt lists it under the problem as "What
  the check requires". Without it the AI only sees "Rewrite this to meet the rubric below" and
  has nothing to go on.
- **At most 2 AI tries per request** at the re-check level: if the first value fails the
  re-check, the writer gets one more try with what's still failing.
- **The writer also retries once on its own when the AI's reply can't be read** as a
  suggestion (up to 2 chat calls per writer call). The retry sits in the writer, so the
  caller's count of tries doesn't change.
- **The request is size-limited**: `rootValue` at most 512 KB, at most 5 earlier suggestions of
  at most 20,000 characters each. Over a limit is 400, before any paid AI call.
- **The profile lookup is cached for a minute**, and a profile alias that doesn't exist is
  warned about once, not on every ask or Checks tab load.
- **Field names come from the server.** A summary place carries `tabName` and `fieldName`, and
  each path step `propertyName`, read from the content types the builder already loads; the
  client falls back to the row's names, then the alias in words.
- **The client reads how a top-level property varies from the document's content type
  structure**, to know which variant holds a block list's value (a block field can be Danish
  while the block list is shared by every language). It does not guess from a missing value.
- **The writer seam (`IContentCheckSuggestionWriter`) is internal for v1.** Only the AI project
  implements it. Making it public later (for example, a rule check that trims a title itself)
  is an additive change.
- **The Checks tab loads `@umbraco-ai/core` with a dynamic import, only when the modal
  opens.** A place only offers Suggest when Umbraco.AI is installed, so the import is always
  there by then. Sites without Umbraco.AI never load it.
- **A suggestion is per place, never per row.** A merged row's places each get their own
  button, because only a place names one field.

Probe (18-12-2026, demo site, never saved): a workspace view wrote values with
`setPropertyValue` into Home's Meta Description, an FAQ answer two blocks deep, and a Rich
Text block's markup. Each showed in its editor on the Content tab, inside the block modals for
the nested ones, and stayed after closing and reopening them. Navigating away brought up the
discard-changes prompt every time. A block's Rich Text value comes back as an object
(`{ markup, blocks }`), not a string. Not tested: keeping blocks embedded in rich text (the
server-side transformer owns that, see R10), Block Grid, and pages in more than one language.

## What changes

**Core** (`src/Umbraco.Community.ContentChecks.Core`)

```text
Suggestions/
├── IContentCheckSuggestionWriter.cs        # internal seam: WriteAsync a field value, PlaceAsync it in a top-level value
├── ContentCheckSuggestionWriteRequest.cs   # field, value now, problems, limits, context, earlier tries
├── ContentCheckSuggestionWriteResult.cs    # value, or declined with a reason
├── IContentCheckSuggestionService.cs       # SuggestAsync(field, value now, earlier suggestions)
├── ContentCheckSuggestionService.cs        # find problems, write, re-check, retry once
├── ContentCheckSuggestionOutcome.cs        # status, value, fixed / still open / not re-checked
├── ContentCheckFieldLocator.cs             # content + path -> the field's value, data type key, editor alias
└── ContentCheckValueOverride.cs            # one top-level value to use in place of the saved one
Policies/ContentCheckResolutionService.cs   # internal overload: resolve with an override, stamps null
Checks/
└── ContentCheckRunRequest.cs               # adds internal IsTrial: skip the report notification
Checks/ContentCheckRunner.cs                # honours IsTrial
Configuration/ContentChecksBuilderExtensions.cs  # registers the service and locator
```

**Web** (`src/Umbraco.Community.ContentChecks.Web`)

```text
Api/Management/Suggestion/
├── SuggestFixController.cs                 # POST suggestion
└── Models/
    ├── SuggestFixRequestModel.cs
    └── SuggestFixResponseModel.cs
Suggestions/
└── ContentCheckSuggestionRateLimiter.cs    # 10 a minute per user, in memory
Summary/ContentCheckSummaryBuilder.cs       # sets CanSuggest and Segment on each place
Summary/CheckSummaryPlace.cs                # adds CanSuggest, Segment
Api/Management/CheckSummary/Models/CheckSummaryPlaceResponseModel.cs  # same
```

**AI** (`src/Umbraco.Community.ContentChecks.AI`)

```text
Suggestions/
├── AIContentCheckSuggestionWriter.cs       # IAIChatService call, rich text transform, IAIPropertyValueDispatcher
├── SuggestionPromptBuilder.cs              # system and user messages
├── SuggestionReply.cs                      # { value, declined, reason }: the output schema
└── ContentChecksSuggestionOptions.cs       # ContentChecks:Suggestions
Configuration/ContentChecksAIBuilderExtensions.cs  # registers writer and options
```

**Backoffice** (`src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src`)

```text
document-checks/
├── suggestions/
│   ├── suggestion.repository.ts            # calls POST suggestion through the generated client
│   ├── apply-suggestion.ts                 # dynamic import of @umbraco-ai/core; place, then applyValueChange
│   ├── suggest-fix.modal-token.ts          # the modal's token and data: place, field name, where
│   └── suggest-fix-modal.element.ts        # To fix, Current, Suggested, Checked; Apply, Try another
├── components/checks-row.element.ts        # Suggest button on a one-place row and each place; Applied line, Undo
├── manifests.ts                            # registers the modal
├── document-checks-summary.types.ts        # place keeps culture, segment, canSuggest
└── document-checks-summary.server.data-source.ts  # stops dropping them
localization/en.ts                          # new keys under contentChecks_suggest*
api/                                        # regenerated client
```

- **Dependencies:** `@umbraco-ai/core` becomes a dev dependency of the client, for types only,
  and is marked external in the Vite build, the same as `@umbraco-cms/backoffice`.
- **Usage and audit:** each AI call shows up in Umbraco.AI's usage analytics and audit log
  under `content-check-suggest-fix`. The audit log keeps prompts, page text included, for 14
  days by default (`AIAuditLogOptions`).
- **Profile system prompt:** Umbraco.AI puts the profile's own system prompt first on every
  call. Ours comes after it. The suggestion profile should have none, or a neutral one; the
  docs for this feature say so.

Not touched: persistence (nothing stored), Deploy and uSync (no entity), cache refreshers
(no cache), search index, the publish gate, the agent tools (agents already fix through
Umbraco.AI's edit tools).
