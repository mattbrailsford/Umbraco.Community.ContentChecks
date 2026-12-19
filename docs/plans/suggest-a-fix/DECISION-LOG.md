# Decision log: Suggest a fix

- **18-12-2026:** v1 covers text fields on the page and inside blocks, for editors. Chosen over
  page-only (only matches ProWorks) and over rule checks fixing themselves without AI first.
  Working inside blocks is where we beat ProWorks.
- **18-12-2026:** One suggestion per field, not one per failing check. Separate suggestions
  for the same field can undo each other, and each would be its own paid AI call.
- **18-12-2026:** Agents are left out. They already fix results through Umbraco.AI's edit
  tools, using the field each result names.
- **18-12-2026:** Rich text is in v1, alongside Textbox and Textarea. Asked for when reviewing
  the brief. ProWorks supports it too.
- **18-12-2026:** All 7 guesses in the brief confirmed as written.
- **18-12-2026:** The endpoint is in Web, the AI call in the AI project behind an internal Core
  seam. Rejected: putting the endpoint in the AI project, which would need it to reference Web
  for auth and the generated client.
- **18-12-2026:** The server finds a field's open problems itself, from stored results or by
  running the field's checks. Rejected: trusting a problem list sent by the browser.
- **18-12-2026:** Re-checks run without cache, storage or the report notification. A trial value
  must never look like a real report to Automate or other listeners.
- **18-12-2026:** Rich text uses Umbraco.AI's `RichTextSimplifiedPropertyValueTransformer`.
  Rejected: parsing `umb-rte-block` tags ourselves.
- **18-12-2026:** Apply stages the value in the open page instead of opening the block editor by
  URL (the Fix spike's route), which the Checks tab doesn't need.
- **18-12-2026:** Probe on the demo site confirmed live writes into top-level, nested block and rich text fields. Probe folder deleted.
- **18-12-2026:** The suggestion profile comes from `appsettings.json` and falls back to Umbraco.AI's default chat profile. Chosen in review.
- **18-12-2026:** Reuse what the Copilot sidebar uses: `IAIPropertyValueDispatcher` (server) to
  place a value at a block path, and `PropertyValueOperationsService` plus
  `UaiDocumentAdapter.applyValueChange` (client) to apply it. Replaces our own block JSON
  writers on both sides, and adds the adapter's read-only field guard. Asked for in review.
- **18-12-2026:** The suggestion shows in a medium sidebar modal, not a panel inside the row. Asked for in review. Opened without a URL: it edits nothing saved.
- **18-12-2026:** The modal's box heading is the field's full where trail, not a separate line under the field name. Asked for in review.
- **18-12-2026:** An applied row keeps its height: the applied note replaces its second line, and Undo replaces the Suggest button. Asked for in review.
- **18-12-2026:** Spec and architecture approved; all 10 guesses confirmed as written. The @umbraco-ai/core import moves to when the modal opens, since the modal uses `uai-disclosure-notice`.
- **18-12-2026:** Plan order: Core and AI first (both against a fake writer), endpoints next, the Checks tab last. The tab needs the regenerated client (T16), which needs the site to run with both endpoints.
- **18-12-2026:** T10 waits for T11 because both write `AIContentCheckSuggestionWriter`; T11 creates it.
- **18-12-2026:** The end-to-end test (T21) needs a real Umbraco.AI chat profile on the demo site; no fake writer ships in the package.
- **18-12-2026** IsTrial only suppresses ContentCheckReportCompletedNotification; the result cache is not skipped (callers need a null ContentStamp); AC7 no-cache behaviour left to T2 (feature-build, task T1, agent)
- **18-12-2026** AC1 spec uses a Textbox title required-property check as stand-in for Search description; override path is identical (feature-build, task 2, agent)
- **18-12-2026** AC3 spec covers only NotApplicable on the override value; 'counts as passing' mapping is T6 (feature-build, task 2, agent)
- **18-12-2026** Override applies only when culture and segment equal the requested ones; a non-matching override is silently ignored, so T5/T6 must pass matching culture/segment or validate (feature-build, task 2, agent)
- **18-12-2026** Locator takes culture/segment and narrows by property variance; path steps reuse ContentCheckLocationStep (Index ignored) (feature-build, task 3, agent)
- **18-12-2026** Blocks embedded inside Rich Text are not walked (no element source exists), so a field there gives NotFound (feature-build, task 3, agent)
- **18-12-2026** Top-level data type key read via IContentTypeService because page.Properties type had empty DataTypeKey in tests (feature-build, task 3, agent)
- **18-12-2026** Writer failure category rides on ContentCheckSuggestionOutcome.FailureCategory of a failed Attempt, instead of a separate result type (feature-build, task 4, agent)
- **18-12-2026** Write result factory is Decline(reason) because Declined is the property the pending spec reads (feature-build, task 4, agent)
- **18-12-2026** Trial runs skip markup checks (they read saved page HTML); T6 lists them as notReChecked (feature-build, task 5, agent)
- **18-12-2026** Open problem = Warn or Fail status, level from live policy; stale stored results fall back to a trial run on the saved value (feature-build, task 5, agent)
- **18-12-2026** ContentCheckOpenProblemFinder takes concrete ContentCheckResolutionService; T7 must register it as one instance with the interface forwarded (feature-build, task 5, agent)
- **18-12-2026** SuggestAsync returns stub WriterUnavailable outcome when problems exist until T6 (feature-build, task 5, agent)
- **18-12-2026** A field whose only open problems are page-HTML ones gets status NotReCheckable with no writer call; mixed fields still get a suggestion with page-HTML problems in notReChecked. T15 canSuggest and T14 status mapping must agree (feature-build, task 6, user)
- **18-12-2026** Retry request gets synthesized Mandatory instructions for maxLength and dropped rich text block; checks matched before/after by check key plus criterion alias (feature-build, task 6, agent)
- **18-12-2026** A placement that loses the field counts as failing; writer failure returns NoPassingValue with FailureCategory/FailureDetails (feature-build, task 6, agent)
- **18-12-2026** Specs for T8 test an internal SuggestionProfileResolver directly since the writer (T10/T11) doesn't exist yet; resolver not in ARCHITECTURE file list (feature-build, task 8, agent)
- **18-12-2026** Page-text 4,000-char cap applies to the text under the 'Other text on the page:' heading, not the whole message (feature-build, task 9, agent)
- **18-12-2026** Rich Text current value goes to the model as markup only; T10 must wrap the reply back into { markup, blocks } (feature-build, task 9, agent)
- **18-12-2026** SuggestionReply is internal; make public in T10 if AIOutputSchema.FromType needs it (feature-build, task 9, agent)
- **18-12-2026** InvalidRequest maps to Blocked; NotFound/Unknown to Unknown; NetworkError/Cancelled to Transient (feature-build, task T10, agent)
- **18-12-2026** AIContentCheckSuggestionWriter created in T10 with PlaceAsync as a NotImplementedException stub because T11 runs after T10; T11 fills it (feature-build, task T10, agent)
- **18-12-2026** Writer takes the concrete RichTextSimplifiedPropertyValueTransformer; T12 must register it and confirm it resolves (feature-build, task T10, agent)
- **18-12-2026** PlaceAsync takes culture and segment (required, before the token) so nested variant properties are written for the right variant; the plan's signature lacked them (T11, feature-build, agent)
- **18-12-2026** A dispatcher error logs a warning and PlaceAsync returns null; the re-check then fails the missing field, instead of throwing a 500 (T11, feature-build, agent)
- **18-12-2026** Rich Text stored form is detected by a JSON object with a markup property; other values, even JSON-looking text, go in as a string (T11, feature-build, agent)
- **18-12-2026** Wiring spec lives in the Unit project: referencing the AI project from Integration hung the full suite (feature-build, task T12, agent)
- **18-12-2026** RichTextSimplifiedPropertyValueTransformer also TryAdd-registered; Umbraco.AI's collection adds it too, last entry wins, one shared instance (feature-build, task T12, agent)
- **18-12-2026** Rate limiter userKey is a plain string and window/limit are constants, not options; T14 chooses the key (feature-build, task 13, agent)
- **18-12-2026** Controller resolves internal suggestion service and limiter via IServiceProvider because the public controller can't take internal types (feature-build, task 14, agent)
- **18-12-2026** 502 is plain ProblemDetails with extensions.category; rootValue/value/basedOn are object? (feature-build, task 14, agent)
- **18-12-2026** A path not matching the page is 404 per SF5 AC3; SPEC.md corrected (feature-build, task 14, agent)
- **18-12-2026** CanSuggest false for fields whose only open problems are page-HTML ones; true for mixed fields (SPEC R4b, user decision at task 6) (feature-build, task 15, user)
- **18-12-2026** ContentCheckLocationDescription gained VariesByCulture/VariesBySegment so the summary matches invariant fields like the suggestion service (feature-build, task 15, agent)
- **18-12-2026** Installed @umbraco-ai/core with --force because backoffice 18.4 peers conflict with the existing openapi-ts pin; lockfile pinned to the 18.9.0 floor, range ^18.9.0 (feature-build, task 18, agent)
- **18-12-2026** Disclosure notice wording is Umbraco.AI's uai-disclosure-notice ('Responses are AI-generated and may be inaccurate'), not the mockup's 'Written by AI' line (feature-build, task 19, agent)
- **18-12-2026** To fix shows only the row's instruction with a level dot from mustFix/suggestions; inner block field name is the alias in words, block names use server fallbackLabel (feature-build, task 19, agent)
- **18-12-2026** Server 429 problem details now also carry retryAfterSeconds because the CMS interceptor drops Retry-After; client reads body then header (feature-build, task 19, agent)
- **18-12-2026** Apply in the modal only submits {suggestion} and closes; placing, basedOn check and refusal are T20 (feature-build, task 19, agent)
- **18-12-2026** The suggest modal does the placing (applySuggestion) and returns previousValue to the opener, because the pending spec needs the refusal shown in the modal (feature-build, task T20, agent)
- **18-12-2026** basedOn compare: empty equals empty, else deep equality of values, also of JSON.parse'd strings, because the generated type is unknown (feature-build, task T20, agent)
- **18-12-2026** Undo writes previousValue ?? null; null goes through ClearValue; applied state keyed by placeKey and kept across tabs on the workspace context (feature-build, task T20, agent)
- **18-12-2026** Confirm body is plain text (no bold field name) and Undo uses own key contentChecksActions_undo, because the test harness loads only package translations (feature-build, task T20, agent)
- **18-12-2026** T21 e2e targets the demo Home's real rows (Add a meta description; grouped FAQ row) since the plan's Search description / Pricing FAQ names don't exist there (feature-build, task 21, agent)
- **18-12-2026** Seed's unanswered FAQ question changed to 'Is Umbraco open source?' because the writer correctly declines questions needing invented facts; older demo DBs need the same edit (feature-build, task 21, agent)
- **18-12-2026** No product bug found by the e2e; nested Umbraco.AI placing works; Home is invariant so place.culture vs active variant not exercised on a multilingual page (feature-build, task 21, agent)
- **18-12-2026** For the PR description: Umbraco.AI's audit log keeps prompts, page text included, for 14 days by default (AIAuditLogOptions.RetentionDays = 14, PersistPrompts = true; confirmed in source at Umbraco.AI 18.9.0; configurable; cleanup not tested at runtime) (feature-build, task 22, agent)
- **18-12-2026** On the first problem search, a page with no stored results runs Free checks only; a rubric that never ran cannot surface a problem there (fits ARCHITECTURE "Metered checks that were failing on it" and SPEC R3 and the paid-call target) (feature-build, whole-feature review, agent)
- **19-12-2026** Real field names come from the server: the summary place carries tabName and fieldName and each path step carries propertyName, all read from the content types the builder already loads. Chosen over resolving names in the client from the document type and structure contexts, which would load more types per row and repeat what the server already knows. The client still falls back to the row's where, then the alias in words, for a server that sends none (feature-build, G3, agent)
- **19-12-2026** The confirm bodies are HTML with the field name in bold (as the mockup), the name escaped with escapeHTML because the CMS confirm renders a string as HTML; Undo asks the same "Replace your changes?" when the field no longer holds what Apply left, so Apply records that value after staging it, not the suggestion's own value (feature-build, G3, agent)
- **19-12-2026** Replace and Undo keep the package's own keys: Umbraco has buttons_undo but no replace key, and the component tests load only package translations (feature-build, G3, agent)
- **19-12-2026** NotReCheckable with nothing waiting for Save means the field varies by language and none was sent; the modal says so instead of "Checked after you save" with an empty list (feature-build, G3, agent)
- **19-12-2026** A rubric's text travels as the result's Guidance: the open finding, open problem and writer problem each carry an optional Guidance, and the prompt lists it under the problem as "What the check requires". Chosen over looking the rubric up from the check config at suggestion time, which would need each check type's config shape (feature-build, follow-up, agent)
- **19-12-2026** The declined reason is shown with a closing full stop only when it does not already end in `.`, `!`, `?` or `…` (whitespace is trimmed first), so a reason is never doubled or cut; the stray dot beside the text was the info icon being shrunk by a long line, fixed with flex: none (feature-build, follow-up, agent)
- **19-12-2026** The client works out which variant holds a block list's value from the content type structure (property variesByCulture / variesBySegment, and the content type's own), not from whether a value is missing; the lookup is async because the structure manager loads on demand (feature-build, follow-up, agent)
- **19-12-2026** The demo seed's patches save Home's draft and publish again only when the page had no unpublished edits, so a patch never publishes someone's unrelated edits, and a patch with nothing to change does not save (feature-build, follow-up, agent)
- **19-12-2026** generate-client sets baseUrl: false on the fetch client so no site's port is baked into client.gen.ts; the backoffice sets the real base URL when it configures the client (feature-build, follow-up, agent)
- **19-12-2026** A block's Rich Text value is read as a JSON node, so `GetValue<string>` gave null and the Required property check always failed on a rich text field in a block, even a filled one (and a suggestion for it could never pass). The element snapshot now returns a node or element as its JSON text, like the saved page does (feature-build, follow-up, agent)
- **19-12-2026** Final demo seed: Home gets a rich text row with real facts and a "lorem ipsum" sentence ("Our monthly meetup", first Thursday at 17:00 in Copenhagen), which fails "Leftover placeholder text" (Free, re-checkable), so the AI can fix it by dropping the placeholder. An empty rich text row was tried first and dropped: it gave the AI nothing to write from. Pricing facts for the title rubric are in Home's Subtitle, because a field's suggestion reads only the page's Text string, Textarea and Rich Text fields (not blocks, and not the Tags property Meta keywords). Each patch is idempotent: the rich text and pricing patches have their own once-only keys, and the FAQ question patch matches the old question, so it does nothing once changed (feature-build, follow-up, agent)
- **19-12-2026** After Apply the fix is shown as pending, not fixed: the failure count stays as it is because it describes the saved page, and a note "N applied, save to keep" (places, in the positive colour) sits beside it, read from the Applied state so Undo, save, leave and a new run clear it. The Checks tab badge is left alone: its hint is built once per summary load from text and colour only, so it can neither follow the Applied state nor carry a tooltip (feature-build, G6, user)
