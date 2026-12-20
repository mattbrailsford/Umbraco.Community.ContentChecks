[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/README.md) | [Spec](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/SPEC.md) | [Decision log](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/DECISION-LOG.md)

> [!IMPORTANT]
> **12 choices were made without you.** Please check each one.
>
> **1. Design: the public controller finds internal services by hand**\
> Plan said: Nothing about how the controller gets the service and rate limiter\
> Built: [`SuggestFixController` asks `IServiceProvider` for them](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web/Api/Management/Suggestion/Controllers/SuggestFixController.cs#L93)
>
> - **A. Keep it** *(recommended)*: the service stays internal, so Core's public API does not grow.
> - B. Make the service and limiter public, and inject them normally.
>
> **2. Design: `@umbraco-ai/core` was installed with `--force`**\
> Plan said: Nothing about the install\
> Built: [dev dependency `^18.9.0`, lockfile pinned to 18.9.0](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/package.json#L22). Backoffice 18.4 peers clash with the existing openapi-ts pin.
>
> - **A. Keep it** *(recommended)*: it only adds this package, chart.js and @kurkle/color, and nothing else moved.
> - B. Fix the peer clash first (bump the openapi-ts pin), then install normally.
>
> **3. Design: the check summary API now sends real field names**\
> Plan said: Nothing about names on the summary (only `canSuggest` and `segment`)\
> Built: [each place carries `tabName` and `fieldName`, each path step `propertyName`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web/Api/Management/CheckSummary/Models/CheckSummaryPlaceResponseModel.cs#L40). The server already loads the content types, so the modal can show "Content › Hero › Title". The client falls back to the alias in words for a server that sends none.
>
> - **A. Keep it** *(recommended)*: the names are right for every field and the client loads no extra types.
> - B. Resolve names in the client from the document type and structure contexts. More types loaded per row.
>
> **4. Behavior: a Rich Text field inside a block is now read as its JSON text**\
> Plan said: Nothing about how block values are read\
> Built: [the element snapshot returns a node as its JSON text](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Core/Policies/Elements/ContentCheckElementInstanceSnapshot.cs#L127), as the saved page does. Before, the value read as null, so the Required property check always failed on a block rich text field, even a filled one. This changes check results on every page, not only for Suggest.
>
> - **A. Keep it** *(recommended)*: it fixes a wrong Fail, and a suggestion for such a field can now pass.
> - B. Limit the change to trial runs and leave normal check runs as they were.
>
> **5. Behavior: a rubric's text is sent to the AI with the problem**\
> Plan said: Nothing about sending the rubric\
> Built: [the prompt adds "What the check requires" under each problem that has guidance](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.AI/Suggestions/SuggestionPromptBuilder.cs#L61). Without it the AI could not know what a rubric check wants, and "Hero Title" got no passing suggestion.
>
> - **A. Keep it** *(recommended)*: the rubric text travels with the result, so nothing is looked up at suggestion time.
> - B. Look the rubric up from the check config instead. Needs each check type's config shape.
>
> **6. Behavior: an unreadable AI reply is retried once, so one click can cost two AI calls**\
> Plan said: Nothing about retrying\
> Built: [`MaxChatCalls = 2`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.AI/Suggestions/AIContentCheckSuggestionWriter.cs#L30). The retry lives in the writer, so it counts as one rate limit hit.
>
> - **A. Keep it** *(recommended)*: most unreadable replies come right on the second try, and the editor sees fewer errors.
> - B. No retry. The editor clicks Try again and pays for that call too.
>
> **7. Behavior: the suggestion request has size limits**\
> Plan said: Nothing about request size\
> Built: [rootValue 512 KB, 5 earlier suggestions, 20,000 characters each](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web/Constants.cs#L232). Over a limit gives a 400. The request drives paid AI calls.
>
> - **A. Keep it** *(recommended)*: it stops one oversize request becoming a large AI bill.
> - B. No limits, and rely on the AI provider's own limit.
>
> **8. Behavior: an Umbraco.AI write failure counts as "failing", not a server error**\
> Plan said: Nothing about the dispatcher failing\
> Built: [warning logged, `PlaceAsync` returns null](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.AI/Suggestions/AIContentCheckSuggestionWriter.cs#L184). The re-check then fails the missing field, so the editor sees "Couldn't find a value that passes".
>
> - **A. Keep it** *(recommended)*: the editor gets a normal message, and the cause is in the log.
> - B. Let it throw, so the editor sees a 5xx error.
>
> **9. Behavior: the first problem search runs Free checks only**\
> Plan said: Metered checks that were failing on the field run again ([ARCHITECTURE](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/ARCHITECTURE.md), SPEC R3)\
> Built: [a page with no stored results runs Free checks only](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Core/Suggestions/ContentCheckOpenProblemFinder.cs#L82). A paid rubric that never ran cannot surface a problem there.
>
> - **A. Keep it** *(recommended)*: no surprise AI cost before the editor has asked for anything paid.
> - B. Run every Metered check on the first search, which costs one AI call per rubric.
>
> **10. UI: the AI notice uses Umbraco.AI's own wording**\
> Plan said: The mockup shows "Written by AI"\
> Built: [`uai-disclosure-notice`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/suggestions/suggest-fix-modal.element.ts#L382) says "Responses are AI-generated and may be inaccurate". It follows the site's disclosure setting.
>
> - **A. Keep it** *(recommended)*: one notice across all Umbraco.AI features, and the site owner controls it.
> - B. Use our own "Written by AI" line.
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/mockups/checks-suggest-modal.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-suggested.png?raw=true) |
>
> **11. UI: Undo asks "Replace your changes?" when the field changed after Apply**\
> Plan said: Undo puts the old value back, with no question (the mockup has the question for Apply only)\
> Built: [`undoSuggestion` asks first when the field no longer holds what Apply left](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/suggestions/apply-suggestion.ts#L265). The question has the field name in bold, and the name is escaped because the CMS renders the text as HTML.
>
> - **A. Keep it** *(recommended)*: Undo cannot throw away the editor's own typing without asking.
> - B. Undo always restores the old value.
>
> | Mockup (Apply) | Built (Undo) |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/mockups/checks-suggest-confirm.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/undo-confirm.png?raw=true) |
>
> **12. UI: a field that varies by language, with no language given, gets its own message**\
> Plan said: Nothing about this case\
> Built: ["This field is different in each language, and no language was given to check a suggestion in. Open the page in a language and try again."](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/localization/en.ts#L59). Before, the modal said "Checked after you save" with an empty list.
>
> - **A. Keep it** *(recommended)*: it says what to do.
> - B. Keep the old "Checked after you save" text.

## Why the change

Editors can now click Suggest on a failing text or rich text field, including fields inside blocks and in other languages, and have AI write a fix they check, apply and save.

## What it looks like

**Where to find it:** Content › any page › Checks tab › Suggest a fix on a row (or on a place, once a merged row is expanded).

**Who can see it:** Editors with Update permission on the page. Readers with Browse only do not get the button. The button also needs a suggestion AI profile: the one named in `ContentChecks:Suggestions:Profile`, else Umbraco.AI's default chat profile.

The Suggest button on a failing row.

![Suggest button](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t17-suggest-button.png?raw=true)

The modal while a suggestion is being written, and when it has one.

| Writing | Suggested |
|---|---|
| ![Loading](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-loading.png?raw=true) | ![Suggested](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-suggested.png?raw=true) |

A field inside a block (an FAQ answer), and the same kind of field with its block's label and real field names.

| FAQ answer | Block label |
|---|---|
| ![FAQ modal](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-faq.png?raw=true) | ![Block label](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/suggest-modal-block-label.png?raw=true) |

A rich text field being fixed (the "lorem ipsum" sentence is dropped).

![Rich text](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/suggest-rich-text.png?raw=true)

After Apply the row says "Applied" and offers Undo. Nothing is saved until the editor saves the page. If the field changed since the suggestion was written, the editor is asked first. Undo asks the same if the field changed after Apply.

| Applied | Replace your changes? (Apply) | Replace your changes? (Undo) |
|---|---|---|
| ![Applied](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t20-applied.png?raw=true) | ![Confirm](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t20-confirm.png?raw=true) | ![Undo confirm](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/undo-confirm.png?raw=true) |

When the suggestion was written from unsaved edits, and when the AI declines or the rate limit is hit.

| Based on unsaved edits | Declined | Rate limited |
|---|---|---|
| ![Unsaved](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/suggest-based-on-unsaved.png?raw=true) | ![Declined](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/suggest-declined.png?raw=true) | ![Rate limited](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/suggest-rate-limited.png?raw=true) |

When the AI reply cannot be read.

![Error](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/screenshots/t21-faq-error-unreadable-reply.png?raw=true)

## How to verify

1. Set a default chat profile in Umbraco.AI (or set `ContentChecks:Suggestions:Profile`). Open Content › Home › Checks and click Check now. You should see a Suggest a fix button on rows that name one text field.
2. Click Suggest on "Add a meta description". The modal shows To fix, Current, Suggested and Checked. Click Apply. The modal closes and the row says "Applied. Save the page to keep it." Reload without saving: the field is back to empty.
3. Apply again, then click Undo. The old value returns. Type in the field after Apply and click Undo: you get "Replace your changes?" with Cancel and Replace.
4. Expand the FAQ group and click Suggest on one answer. Apply it, then check the answer inside the block on the Content tab. Click Save and it stays.
5. Type in the meta description yourself, then Suggest and Apply on an older suggestion. You should get "Replace your changes?" with Cancel and Replace.
6. Find the Home row with the "lorem ipsum" sentence in rich text and click Suggest. The suggestion keeps the real facts (first Thursday, 17:00, Copenhagen) and drops the placeholder. The Hero Title row should also get a passing suggestion.
7. Multilingual: open Content › Multilingual FAQ, switch to Danish, open the Checks tab and click Check now. Click Suggest on the FAQ answer row (question "Er Umbraco open source?"). Apply it, then open the block on the Content tab: the Danish answer holds the suggestion. Switch to English: the English answer is unchanged. Nothing is saved until you save.
8. Click Try another a few times. Each value should differ from the earlier ones.
9. Click Suggest 11 times in a minute. The 11th shows the "10 suggestions in the last minute" message.
10. Log in as a user with Browse but not Update on the page. There should be no Suggest button.
11. Remove the profile setting and the default chat profile. There should be no Suggest button on any row.

## Good to know

- Umbraco.AI's audit log keeps prompts, page text included, for 14 days by default (`AIAuditLogOptions.RetentionDays = 14`, confirmed in Umbraco.AI 18.9.0 source). It is configurable, and cleanup was not tested at runtime.
- Older demo databases need the seed FAQ question edited to "Is Umbraco open source?". The AI correctly declines a question that needs facts it does not have. The demo seed now also adds a Multilingual FAQ page, a rich text row and pricing facts on Home. Each patch runs once, and saves Home as a draft only (it publishes again only if the page had no unpublished edits).
- A field's suggestion reads only the page's Text string, Textarea and Rich Text fields, not blocks or the Tags property.
- No Suggest on fields that only carry page-HTML problems (such as image alt text). Those are checked after Save.
- Blocks embedded inside rich text are not walked, so a field there gives "not found".
- Nothing is stored and no database change is made. Re-checks never use the cache or send the report notification.
- Each AI call is logged under `content-check-suggest-fix` in Umbraco.AI usage and audit.
- A suggestion profile should have no system prompt, or a neutral one. Umbraco.AI puts the profile's prompt first.
- The rate limit (10 a minute per user) is per server, so a load-balanced site counts on each server.

## Change outline

How a suggestion is found, written, re-checked and applied.

![Suggestion flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/docs/plans/suggest-a-fix/diagrams/suggest-flow.svg?raw=true)

The new endpoint and the changed one.

```diff
+ POST /umbraco/content-checks/management/api/v1/suggestion
+   200 Suggested | Declined | NoPassingValue | NothingToFix | NotReCheckable
+   400 not a text field, or request over a size limit | 403 no Update | 404 not found | 409 no writer or profile
+   429 rate limit (Retry-After, retryAfterSeconds) | 502 AI provider failed
  GET /umbraco/content-checks/management/api/v1/check-summary/{contentKey}
+   each place also carries canSuggest: boolean, segment: string | null, tabName, fieldName
+   each path step also carries propertyName
```

The new setting.

```diff
  {
    "ContentChecks": {
+     "Suggestions": { "Profile": "content-suggestions" }   // empty: Umbraco.AI's default chat profile
    }
  }
```

Where the code went.

```diff
  Core
+ Suggestions/  field locator, open problem finder, suggestion service, writer seam (internal)
~ Checks/ContentCheckRunRequest.cs  # new internal IsTrial: skip the report notification
~ Policies/ContentCheckResolutionService.cs  # resolve with one top-level value overridden
~ Policies/Elements/ContentCheckElementInstanceSnapshot.cs  # block rich text read as JSON text
  AI
+ Suggestions/  Umbraco.AI writer (one retry), prompt builder (rubric text), reply schema, options
  Web
+ Api/Management/Suggestion/SuggestFixController.cs  # size limits
+ Suggestions/ContentCheckSuggestionRateLimiter.cs
~ Summary/  canSuggest, segment and real field names on each place
  Backoffice
+ document-checks/suggestions/  repository, apply, modal
~ components/checks-row.element.ts  # Suggest button, Applied line, Undo
```

<details>
<summary>Checked and fine (13)</summary>

- Trial re-checks skip markup checks and the notification: [`ContentCheckRunner.cs`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Core/Checks/ContentCheckRunner.cs).
- A page-HTML-only field returns NotReCheckable with no AI call, and `canSuggest` agrees (user call at T6).
- The resolver is tested directly and is not in the architecture file list.
- The 4,000-character cap applies to the other-text part of the prompt, not the whole message.
- Rich text goes to the model as markup only; the writer wraps the reply back into `{ markup, blocks }`.
- Apply and Undo are done in the modal and the Checks tab; Undo writes the old value (or clears it).
- Wiring spec lives in the Unit project, because referencing the AI project from Integration hung the suite.
- The 429 body also carries `retryAfterSeconds`, because the CMS interceptor drops `Retry-After`.
- Whole-feature review fixes: Update permission, one shared eligibility rule, limited paid re-runs.
- The client finds which language holds a block list's value from the content type structure, so a field in a shared block list no longer 404s ([`apply-suggestion.ts`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/suggestions/apply-suggestion.ts#L162)).
- The suggestion profile answer is cached for 1 minute, with one warning per alias ([`SuggestionProfileResolver.cs`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.AI/Suggestions/SuggestionProfileResolver.cs#L20)).
- The declined reason gets a closing full stop only when it has none, and the stray dot was a shrunk icon, now fixed.
- `generate-client` no longer bakes a site's port into `client.gen.ts` ([`generate-openapi.js`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/530258866e7d44b1d676ba0ec96277facf9ce11a/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/scripts/generate-openapi.js#L51)).

</details>

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

<!-- described-at: 530258866e7d44b1d676ba0ec96277facf9ce11a -->

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3ckBvGqh6k7YLL6NG2v
