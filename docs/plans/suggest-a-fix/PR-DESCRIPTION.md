[Plan folder](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/README.md) | [Spec](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/SPEC.md) | [Decision log](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/DECISION-LOG.md)

> [!IMPORTANT]
> **5 choices were made without you.** Please check each one.
>
> **1. Design: the public controller finds internal services by hand**\
> Plan said: Nothing about how the controller gets the service and rate limiter\
> Built: [`SuggestFixController` asks `IServiceProvider` for them](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.Web/Api/Management/Suggestion/Controllers/SuggestFixController.cs#L93)
>
> - **A. Keep it** *(recommended)*: the service stays internal, so Core's public API does not grow.
> - B. Make the service and limiter public, and inject them normally.
>
> **2. Design: `@umbraco-ai/core` was installed with `--force`**\
> Plan said: Nothing about the install\
> Built: [dev dependency `^18.9.0`, lockfile pinned to 18.9.0](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/package.json#L22). Backoffice 18.4 peers clash with the existing openapi-ts pin.
>
> - **A. Keep it** *(recommended)*: it only adds this package, chart.js and @kurkle/color, and nothing else moved.
> - B. Fix the peer clash first (bump the openapi-ts pin), then install normally.
>
> **3. Behavior: an Umbraco.AI write failure counts as "failing", not a server error**\
> Plan said: Nothing about the dispatcher failing\
> Built: [warning logged, `PlaceAsync` returns null](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.AI/Suggestions/AIContentCheckSuggestionWriter.cs#L184). The re-check then fails the missing field, so the editor sees "Couldn't find a value that passes".
>
> - **A. Keep it** *(recommended)*: the editor gets a normal message, and the cause is in the log.
> - B. Let it throw, so the editor sees a 5xx error.
>
> **4. Behavior: the first problem search runs Free checks only**\
> Plan said: Metered checks that were failing on the field run again ([ARCHITECTURE](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/ARCHITECTURE.md), SPEC R3)\
> Built: [a page with no stored results runs Free checks only](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.Core/Suggestions/ContentCheckOpenProblemFinder.cs#L82). A paid rubric that never ran cannot surface a problem there.
>
> - **A. Keep it** *(recommended)*: no surprise AI cost before the editor has asked for anything paid.
> - B. Run every Metered check on the first search, which costs one AI call per rubric.
>
> **5. UI: the AI notice uses Umbraco.AI's own wording**\
> Plan said: The mockup shows "Written by AI"\
> Built: [`uai-disclosure-notice`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.Web.StaticAssets/Client/src/document-checks/suggestions/suggest-fix-modal.element.ts#L382) says "Responses are AI-generated and may be inaccurate". It follows the site's disclosure setting.
>
> - **A. Keep it** *(recommended)*: one notice across all Umbraco.AI features, and the site owner controls it.
> - B. Use our own "Written by AI" line.
>
> | Mockup | Built |
> |---|---|
> | ![Mockup](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/mockups/checks-suggest-modal.png?raw=true) | ![Built](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-suggested.png?raw=true) |

## Why the change

Editors can now click Suggest on a failing text or rich text field, and have AI write a fix they check, apply and save.

## What it looks like

**Where to find it:** Content › any page › Checks tab › Suggest a fix on a row (or on a place, once a merged row is expanded).

**Who can see it:** Editors with Update permission on the page. Readers with Browse only do not get the button. The button also needs a suggestion AI profile: the one named in `ContentChecks:Suggestions:Profile`, else Umbraco.AI's default chat profile.

The Suggest button on a failing row.

![Suggest button](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t17-suggest-button.png?raw=true)

The modal while a suggestion is being written, and when it has one.

| Writing | Suggested |
|---|---|
| ![Loading](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-loading.png?raw=true) | ![Suggested](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-suggested.png?raw=true) |

A field inside a block (an FAQ answer).

![FAQ modal](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t19-suggest-modal-faq.png?raw=true)

After Apply the row says "Applied" and offers Undo. Nothing is saved until the editor saves the page. If the field changed since the suggestion was written, the editor is asked first.

| Applied | Replace your changes? |
|---|---|
| ![Applied](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t20-applied.png?raw=true) | ![Confirm](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t20-confirm.png?raw=true) |

When the AI reply cannot be read.

![Error](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/screenshots/t21-faq-error-unreadable-reply.png?raw=true)

## How to verify

1. Set a default chat profile in Umbraco.AI (or set `ContentChecks:Suggestions:Profile`). Open Content › Home › Checks and click Check now. You should see a Suggest a fix button on rows that name one text field.
2. Click Suggest on "Add a meta description". The modal shows To fix, Current, Suggested and Checked. Click Apply. The modal closes and the row says "Applied. Save the page to keep it." Reload without saving: the field is back to empty.
3. Apply again, then click Undo. The old value returns.
4. Expand the FAQ group and click Suggest on one answer. Apply it, then check the answer inside the block on the Content tab. Click Save and it stays.
5. Type in the meta description yourself, then Suggest and Apply on an older suggestion. You should get "Replace your changes?" with Cancel and Replace.
6. Click Try another a few times. Each value should differ from the earlier ones.
7. Click Suggest 11 times in a minute. The 11th shows the "10 suggestions in the last minute" message.
8. Log in as a user with Browse but not Update on the page. There should be no Suggest button.
9. Remove the profile setting and the default chat profile. There should be no Suggest button on any row.

## Good to know

- Umbraco.AI's audit log keeps prompts, page text included, for 14 days by default (`AIAuditLogOptions.RetentionDays = 14`, confirmed in Umbraco.AI 18.9.0 source). It is configurable, and cleanup was not tested at runtime.
- Older demo databases need the seed FAQ question edited to "Is Umbraco open source?". The AI correctly declines a question that needs facts it does not have.
- No Suggest on fields that only carry page-HTML problems (such as image alt text). Those are checked after Save.
- Blocks embedded inside rich text are not walked, so a field there gives "not found".
- Nothing is stored and no database change is made. Re-checks never use the cache or send the report notification.
- Each AI call is logged under `content-check-suggest-fix` in Umbraco.AI usage and audit.
- A suggestion profile should have no system prompt, or a neutral one. Umbraco.AI puts the profile's prompt first.
- The rate limit (10 a minute per user) is per server, so a load-balanced site counts on each server.

## Change outline

How a suggestion is found, written, re-checked and applied.

![Suggestion flow](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/docs/plans/suggest-a-fix/diagrams/suggest-flow.svg?raw=true)

The new endpoint and the changed one.

```diff
+ POST /umbraco/content-checks/management/api/v1/suggestion
+   200 Suggested | Declined | NoPassingValue | NothingToFix | NotReCheckable
+   400 not a text field | 403 no Update | 404 not found | 409 no writer or profile
+   429 rate limit (Retry-After, retryAfterSeconds) | 502 AI provider failed
  GET /umbraco/content-checks/management/api/v1/check-summary/{contentKey}
+   each place also carries canSuggest: boolean, segment: string | null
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
  AI
+ Suggestions/  Umbraco.AI writer, prompt builder, reply schema, options
  Web
+ Api/Management/Suggestion/SuggestFixController.cs
+ Suggestions/ContentCheckSuggestionRateLimiter.cs
~ Summary/  canSuggest and segment on each place
  Backoffice
+ document-checks/suggestions/  repository, apply, modal
~ components/checks-row.element.ts  # Suggest button, Applied line, Undo
```

<details>
<summary>Checked and fine (9)</summary>

- Trial re-checks skip markup checks and the notification: [`ContentCheckRunner.cs`](https://github.com/mattbrailsford/Umbraco.Community.ContentChecks/blob/806fd2514d87b6d03be3bd26ca51ff777b79f664/src/Umbraco.Community.ContentChecks.Core/Checks/ContentCheckRunner.cs).
- A page-HTML-only field returns NotReCheckable with no AI call, and `canSuggest` agrees (user call at T6).
- The resolver is tested directly and is not in the architecture file list.
- The 4,000-character cap applies to the other-text part of the prompt, not the whole message.
- Rich text goes to the model as markup only; the writer wraps the reply back into `{ markup, blocks }`.
- Apply and Undo are done in the modal and the Checks tab; Undo writes the old value (or clears it).
- Wiring spec lives in the Unit project, because referencing the AI project from Integration hung the suite.
- The 429 body also carries `retryAfterSeconds`, because the CMS interceptor drops `Retry-After`.
- Whole-feature review fixes: Update permission, one shared eligibility rule, limited paid re-runs.

</details>

**Before merge:** once you've tested this, run `/pr-ready` to archive its plan and mark this ready for review.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01V2t3ckBvGqh6k7YLL6NG2v
