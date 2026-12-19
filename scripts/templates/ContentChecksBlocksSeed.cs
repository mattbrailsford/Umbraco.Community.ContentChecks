// ContentChecksBlocksSeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On first startup it fills the Home
// page's block list with about 19 blocks (testimonials, FAQs with nested FAQ items, rich text and
// images) and adds Required property checks for them, so the Checks tab has realistic, mixed
// results: some blocks share the same missing field, some nested items fail, and some pass.
// It needs no AI keys. It only runs once (tracked in Umbraco's key-value store, separate from the
// Home page policy seed), so deleting or changing the content or policies by hand sticks.
// Small patches also run once each on a database seeded earlier: the unanswered FAQ question; a rich
// text row whose text still holds "lorem ipsum" (fails "Leftover placeholder text", with real
// sentences beside it, so a rich text suggestion can be tried); and plain pricing facts in Home's
// subtitle (the pricing rubric on the title needs them: a suggestion is written from the page's
// other Text string, Textarea and Rich Text fields, not from its blocks, tags or block text).
// A patch saves Home's draft, and publishes it again only when it had no unpublished edits.

using System.Text.Json;
using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksBlocksSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksBlocksSeedHandler>();
}

public class ContentChecksBlocksSeedHandler(
    IContentTypeService contentTypeService,
    IDataTypeService dataTypeService,
    IContentService contentService,
    IMediaService mediaService,
    IShortStringHelper shortStringHelper,
    PropertyEditorCollection propertyEditors,
    IConfigurationEditorJsonSerializer configurationSerializer,
    IContentCheckPolicyService policyService,
    IKeyValueService keyValueService,
    ILogger<ContentChecksBlocksSeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string DoneKey = "ContentChecks.Demo.BlocksSeeded";
    private const string PlaceholderRichTextDoneKey = "ContentChecks.Demo.PlaceholderRichTextRowSeeded";
    private const string EmptyRichTextFilledKey = "ContentChecks.Demo.PlaceholderRichTextRowFacts";
    private const string PricingFactsDoneKey = "ContentChecks.Demo.HomePricingFactsInSubtitle";
    private const string OldPricingFactsInKeywords = "Pricing: Starter 9 EUR per month, Team 29 EUR per month, Business 79 EUR per month. All plans are billed monthly and can be cancelled at any time.";
    private const string PricingFacts = "Pricing: Starter 9 EUR per month, Team 29 EUR per month, Business 79 EUR per month. All plans are billed monthly and can be cancelled at any time.";
    private const string PlaceholderText = "Lorem ipsum dolor sit amet, consectetur adipiscing elit.";
    private const string PlaceholderRichTextHtml = "<h2>Our monthly meetup</h2><p>We meet on the first Thursday of every month at 17:00 in Copenhagen. Anyone is welcome, and you can bring a colleague along. " + PlaceholderText + "</p>";
    private const string OldUnansweredQuestion = "Where can I get help?";
    private const string NewUnansweredQuestion = "Is Umbraco open source?";
    private const string HomeAlias = "home";
    private const string BlocksPropertyAlias = "contentRows";
    private const string BlockListEditorAlias = "Umbraco.BlockList";
    private const string TextBoxEditorAlias = "Umbraco.TextBox";
    private const string TextAreaEditorAlias = "Umbraco.TextArea";
    private const string RichTextEditorAlias = "Umbraco.RichText";
    private const string MediaPickerEditorAlias = "Umbraco.MediaPicker3";

    private static readonly Guid[] SampleImageKeys =
    [
        Guid.Parse("3c6c415c-35a0-4629-891e-683506250c31"), // Chairs lamps
        Guid.Parse("167ee715-53ff-4a8b-ab50-7d630c8448fa"), // Community front row
        Guid.Parse("0521b485-98b6-409d-ad35-8745f3e4287c"), // Codegarden keynote
        Guid.Parse("13e63ebb-2f82-4e65-84f0-e3b79241a971"), // Say cheese
    ];

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is not null)
            {
                // Older demo databases were seeded with another unanswered question; fix it in place.
                PatchOlderUnansweredQuestion();
                RewritePlaceholderRichTextRow();
                AddPlaceholderRichTextRow();
                AddHomePricingFacts();
                return;
            }

            var home = contentTypeService.Get(HomeAlias);
            if (home is null)
            {
                logger.LogWarning("Could not seed the demo blocks: no '{Alias}' document type.", HomeAlias);
                return;
            }

            var faqItem = await EnsureElementTypeAsync("faqItem", "FAQ Item", "icon-help-alt", [
                ("question", "Question", Constants.DataTypes.Guids.TextstringGuid),
                ("answer", "Answer", Constants.DataTypes.Guids.TextareaGuid),
            ]);
            var faqItemsDataType = await EnsureFaqItemsDataTypeAsync(faqItem.Key);
            var faq = await EnsureElementTypeAsync("faq", "FAQ", "icon-help", [
                ("heading", "Heading", Constants.DataTypes.Guids.TextstringGuid),
                ("items", "Items", faqItemsDataType.Key),
            ]);
            var testimonial = await EnsureElementTypeAsync("testimonial", "Testimonial", "icon-quote", [
                ("quote", "Quote", Constants.DataTypes.Guids.TextareaGuid),
                ("author", "Author", Constants.DataTypes.Guids.TextstringGuid),
                ("role", "Role", Constants.DataTypes.Guids.TextstringGuid),
            ]);

            await AllowBlocksOnHomeAsync(home, [
                (testimonial.Key, "**Testimonial:** ${ author != '' ? author : '[No author]' }"),
                (faq.Key, "**FAQ:** ${ heading != '' ? heading : '[No heading]' }"),
            ]);

            await SavePoliciesAsync(home, faq, faqItem, testimonial, ct);

            if (!AddBlocksToHome(home, faq, faqItem, testimonial))
            {
                return;
            }

            keyValueService.SetValue(DoneKey, "true");
            logger.LogInformation("Seeded the demo Home page blocks and block checks.");
            AddPlaceholderRichTextRow();
            AddHomePricingFacts();
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the demo Home page blocks.");
        }
    }

    // Older seeds left "Where can I get help?" unanswered, which the AI can't answer from general
    // knowledge. Rewrites that one empty item to the current question. Does nothing when the item
    // isn't there (already patched, answered or deleted by hand). Never throws.
    private void PatchOlderUnansweredQuestion()
    {
        try
        {
            var home = contentService.GetRootContent().FirstOrDefault(c => c.ContentType.Alias == HomeAlias);
            if (home is null || home.GetValue<string>(BlocksPropertyAlias) is not { Length: > 0 } json
                || JsonNode.Parse(json) is not JsonObject rows)
            {
                return;
            }

            var patched = false;
            foreach (var faqBlock in (rows["contentData"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var itemsValue = (faqBlock["values"] as JsonArray ?? []).OfType<JsonObject>()
                    .FirstOrDefault(v => v["alias"]?.GetValue<string>() == "items");
                var items = itemsValue?["value"];
                var storedAsText = items is JsonValue text && text.TryGetValue<string>(out _);
                var inner = storedAsText ? JsonNode.Parse(items!.GetValue<string>()) : items;
                if (inner is null || !PatchItems(inner))
                {
                    continue;
                }

                // Keep the shape it was stored in (JSON text or object).
                itemsValue!["value"] = storedAsText ? inner.ToJsonString() : inner;
                patched = true;
            }

            if (!patched)
            {
                return;
            }

            SaveBlocks(home, rows);

            logger.LogInformation("Updated the unanswered demo FAQ question to '{Question}'.", NewUnansweredQuestion);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not update the older demo FAQ question.");
        }
    }

    // Adds one rich text row to the end of Home's blocks, once, with two real sentences and a "lorem
    // ipsum" one, so "Leftover placeholder text" fails on its rich text. Does nothing when a row
    // already holds placeholder text, or when the rich text row type or the blocks aren't there yet
    // (it tries again next start). Never throws.
    private void AddPlaceholderRichTextRow()
    {
        try
        {
            if (keyValueService.GetValue(PlaceholderRichTextDoneKey) is not null)
            {
                return;
            }

            var richTextRow = contentTypeService.Get("richTextRow");
            var home = contentService.GetRootContent().FirstOrDefault(c => c.ContentType.Alias == HomeAlias);
            if (richTextRow is null || home is null || home.GetValue<string>(BlocksPropertyAlias) is not { Length: > 0 } json
                || JsonNode.Parse(json) is not JsonObject rows
                || rows["contentData"] is not JsonArray contentData
                || rows["expose"] is not JsonArray expose
                || rows["layout"]?[BlockListEditorAlias] is not JsonArray layout)
            {
                return;
            }

            if (!contentData.OfType<JsonObject>().Any(b => RichContentOf(b, richTextRow.Key) is { } rc && HoldsPlaceholder(rc)))
            {
                var block = Block(richTextRow.Key, ("richContent", RichTextEditorAlias, RichTextValue(PlaceholderRichTextHtml)));
                var key = block["key"]!.GetValue<string>();
                contentData.Add(block);
                expose.Add(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null });
                layout.Add(new JsonObject { ["contentKey"] = key });
                SaveBlocks(home, rows);
                logger.LogInformation("Added a rich text row with placeholder text to the demo Home page.");
            }

            keyValueService.SetValue(PlaceholderRichTextDoneKey, "true");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not add the demo rich text row with placeholder text.");
        }
    }

    // Earlier seeds added a rich text row with no text, or with too few facts for the AI to fix the
    // placeholder from. Rewrites it to the text AddPlaceholderRichTextRow uses. Once; leaves rows that
    // hold other text alone.
    private void RewritePlaceholderRichTextRow()
    {
        try
        {
            if (keyValueService.GetValue(EmptyRichTextFilledKey) is not null)
            {
                return;
            }

            var richTextRow = contentTypeService.Get("richTextRow");
            var home = contentService.GetRootContent().FirstOrDefault(c => c.ContentType.Alias == HomeAlias);
            if (richTextRow is null || home is null || home.GetValue<string>(BlocksPropertyAlias) is not { Length: > 0 } json
                || JsonNode.Parse(json) is not JsonObject rows)
            {
                return;
            }

            var changed = false;
            foreach (var block in (rows["contentData"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (RichContentOf(block, richTextRow.Key) is { } richContent && (HoldsNoText(richContent) || HoldsPlaceholder(richContent))
                    && StoredMarkup(richContent) != PlaceholderRichTextHtml)
                {
                    richContent["value"] = RichTextValue(PlaceholderRichTextHtml);
                    changed = true;
                }
            }

            if (changed)
            {
                SaveBlocks(home, rows);
                logger.LogInformation("Rewrote the demo rich text row with placeholder text.");
            }

            keyValueService.SetValue(EmptyRichTextFilledKey, "true");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not rewrite the demo rich text row.");
        }
    }

    private static JsonObject? RichContentOf(JsonObject block, Guid richTextRowKey)
        => block["contentTypeKey"]?.GetValue<string>() == richTextRowKey.ToString()
            ? (block["values"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(v => v["alias"]?.GetValue<string>() == "richContent")
            : null;

    private static string? StoredMarkup(JsonObject richContent)
    {
        if (richContent["value"] is not JsonValue text || !text.TryGetValue<string>(out var stored))
        {
            return null;
        }

        return stored.StartsWith('{') && JsonNode.Parse(stored) is JsonObject rich ? rich["markup"]?.GetValue<string>() : stored;
    }

    private static bool HoldsNoText(JsonObject richContent) => string.IsNullOrWhiteSpace(StoredMarkup(richContent));

    private static bool HoldsPlaceholder(JsonObject richContent)
        => StoredMarkup(richContent)?.Contains(PlaceholderText, StringComparison.OrdinalIgnoreCase) == true;

    // Puts plain pricing facts in Home's subtitle, once, so the pricing rubric on the title can be met.
    // An earlier seed put them in Meta keywords, a Tags property the suggestion never reads: they are
    // taken out of there again. Does nothing when the page has no such properties. Never throws.
    private void AddHomePricingFacts()
    {
        try
        {
            if (keyValueService.GetValue(PricingFactsDoneKey) is not null)
            {
                return;
            }

            var home = contentService.GetRootContent().FirstOrDefault(c => c.ContentType.Alias == HomeAlias);
            if (home is null || !home.HasProperty("subtitle"))
            {
                return;
            }

            var keywords = home.GetValue<string>("metaKeywords");
            var subtitle = home.GetValue<string>("subtitle");
            var fixKeywords = keywords is not null && keywords.Contains(OldPricingFactsInKeywords, StringComparison.Ordinal);
            var addToSubtitle = subtitle is null || !subtitle.Contains(PricingFacts, StringComparison.Ordinal);

            // Nothing to change means no save, so no extra page version.
            if (fixKeywords || addToSubtitle)
            {
                SaveHome(home, () =>
                {
                    if (fixKeywords)
                    {
                        var restored = keywords!.Replace(" | " + OldPricingFactsInKeywords, string.Empty).Replace(OldPricingFactsInKeywords, string.Empty).Trim();
                        home.SetValue("metaKeywords", restored.Length == 0 ? null : restored);
                    }

                    if (addToSubtitle)
                    {
                        home.SetValue("subtitle", string.IsNullOrWhiteSpace(subtitle) ? PricingFacts : $"{subtitle!.TrimEnd('.', ' ')}. {PricingFacts}");
                    }
                });
                logger.LogInformation("Added pricing facts to the demo Home page subtitle.");
            }

            keyValueService.SetValue(PricingFactsDoneKey, "true");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not add pricing facts to the demo Home page.");
        }
    }

    // Saves Home's blocks as a draft. Publishes again only when the published page matched the draft
    // before, so a patch never publishes someone's unrelated unpublished edits.
    private void SaveBlocks(IContent home, JsonObject rows)
        => SaveHome(home, () => home.SetValue(BlocksPropertyAlias, rows.ToJsonString()));

    private void SaveHome(IContent home, Action change)
    {
        var publishAgain = home.Published && !home.Edited;
        change();
        contentService.Save(home);
        if (publishAgain)
        {
            contentService.Publish(home, ["*"]);
        }
    }

    private static bool PatchItems(JsonNode innerBlockList)
    {
        var changed = false;
        foreach (var item in (innerBlockList["contentData"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var values = (item["values"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var question = values.FirstOrDefault(v => v["alias"]?.GetValue<string>() == "question");
            var answer = values.FirstOrDefault(v => v["alias"]?.GetValue<string>() == "answer");
            if (question?["value"] is JsonValue q && q.TryGetValue<string>(out var text) && text == OldUnansweredQuestion
                && (answer is null || string.IsNullOrWhiteSpace(answer["value"]?.ToString())))
            {
                question["value"] = NewUnansweredQuestion;
                changed = true;
            }
        }

        return changed;
    }

    private async Task<IContentType> EnsureElementTypeAsync(
        string alias, string name, string icon, (string Alias, string Name, Guid DataTypeKey)[] properties)
    {
        var existing = contentTypeService.Get(alias);
        if (existing is not null)
        {
            return existing;
        }

        var elementType = new ContentType(shortStringHelper, -1)
        {
            Alias = alias,
            Name = name,
            Icon = icon,
            IsElement = true,
        };
        elementType.AddPropertyGroup("content", "Content");

        foreach (var (propertyAlias, propertyName, dataTypeKey) in properties)
        {
            var dataType = await dataTypeService.GetAsync(dataTypeKey)
                ?? throw new InvalidOperationException($"Data type {dataTypeKey} not found.");
            elementType.AddPropertyType(
                new PropertyType(shortStringHelper, dataType) { Alias = propertyAlias, Name = propertyName },
                "content");
        }

        var result = await contentTypeService.CreateAsync(elementType, Constants.Security.SuperUserKey);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Could not create element type '{alias}': {result.Result}.");
        }

        return contentTypeService.Get(alias)!;
    }

    private async Task<IDataType> EnsureFaqItemsDataTypeAsync(Guid faqItemKey)
    {
        const string name = "FAQ Items";
        var existing = await dataTypeService.GetAsync(name);
        if (existing is not null)
        {
            return existing;
        }

        var dataType = new DataType(propertyEditors[BlockListEditorAlias], configurationSerializer)
        {
            Name = name,
            EditorUiAlias = "Umb.PropertyEditorUi.BlockList",
            ConfigurationData = new Dictionary<string, object>
            {
                ["blocks"] = new[]
                {
                    new Dictionary<string, object>
                    {
                        ["contentElementTypeKey"] = faqItemKey,
                        ["label"] = "${ question }",
                    },
                },
            },
        };

        var result = await dataTypeService.CreateAsync(dataType, Constants.Security.SuperUserKey);
        return result.Success
            ? result.Result
            : throw new InvalidOperationException($"Could not create the '{name}' data type: {result.Status}.");
    }

    // The Home page's block list only accepts the block types its data type lists, so add ours.
    private async Task AllowBlocksOnHomeAsync(IContentType home, (Guid Key, string Label)[] blocks)
    {
        var propertyType = home.CompositionPropertyTypes.FirstOrDefault(p => p.Alias == BlocksPropertyAlias)
            ?? throw new InvalidOperationException($"'{HomeAlias}' has no '{BlocksPropertyAlias}' property.");
        var dataType = await dataTypeService.GetAsync(propertyType.DataTypeKey)
            ?? throw new InvalidOperationException("The Home block list data type was not found.");

        var configuration = JsonNode.Parse(configurationSerializer.Serialize(dataType.ConfigurationData))!.AsObject();
        var allowed = configuration["blocks"] as JsonArray ?? [];
        var changed = false;
        foreach (var (key, label) in blocks)
        {
            if (allowed.Any(b => string.Equals(b?["contentElementTypeKey"]?.GetValue<string>(), key.ToString(), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            allowed.Add(new JsonObject { ["contentElementTypeKey"] = key.ToString(), ["label"] = label });
            changed = true;
        }

        if (!changed)
        {
            return;
        }

        configuration["blocks"] = allowed;
        dataType.ConfigurationData = configurationSerializer.Deserialize<Dictionary<string, object>>(configuration.ToJsonString())
            ?? throw new InvalidOperationException("Could not read the block list configuration.");
        var result = await dataTypeService.UpdateAsync(dataType, Constants.Security.SuperUserKey);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Could not update the Home block list data type: {result.Status}.");
        }
    }

    private async Task SavePoliciesAsync(
        IContentType home, IContentType faq, IContentType faqItem, IContentType testimonial, CancellationToken ct)
    {
        var imageRow = contentTypeService.Get("imageRow");
        var richTextRow = contentTypeService.Get("richTextRow");

        await SavePolicyAsync("demoTestimonial", "Testimonial", testimonial, [
            RequiredProperty("Testimonial author required", "author", RequirementLevel.Mandatory),
        ], ct);
        await SavePolicyAsync("demoFaq", "FAQ", faq, [
            RequiredProperty("FAQ heading recommended", "heading", RequirementLevel.Recommended),
        ], ct);
        await SavePolicyAsync("demoFaqItem", "FAQ item", faqItem, [
            RequiredProperty("FAQ answer required", "answer", RequirementLevel.Mandatory),
        ], ct);

        if (imageRow is not null)
        {
            await SavePolicyAsync("demoImageRow", "Image row", imageRow, [
                RequiredProperty("Image caption recommended", "caption", RequirementLevel.Recommended),
            ], ct);
        }

        if (richTextRow is not null)
        {
            await SavePolicyAsync("demoRichTextRow", "Rich text row", richTextRow, [
                RequiredProperty("Rich text content required", "richContent", RequirementLevel.Mandatory),
            ], ct);
        }
    }

    private async Task SavePolicyAsync(
        string alias, string name, IContentType contentType, IReadOnlyList<ContentCheckPolicyCheck> checks, CancellationToken ct)
    {
        if (await policyService.GetPolicyByAliasAsync(alias, ct) is not null)
        {
            return;
        }

        await policyService.SavePolicyAsync(
            new ContentCheckPolicy { Alias = alias, Name = name, ContentTypeKey = contentType.Key, Checks = checks },
            ct);
    }

    // Returns false (and leaves the done-key unset) when the Home page isn't there yet.
    private bool AddBlocksToHome(IContentType homeType, IContentType faq, IContentType faqItem, IContentType testimonial)
    {
        var home = contentService.GetRootContent().FirstOrDefault(c => c.ContentType.Key == homeType.Key);
        if (home is null)
        {
            logger.LogWarning("Could not seed the demo Home page blocks: no Home page content yet.");
            return false;
        }

        var existing = home.GetValue<string>(BlocksPropertyAlias);
        var value = string.IsNullOrWhiteSpace(existing)
            ? new JsonObject()
            : JsonNode.Parse(existing)!.AsObject();
        var contentData = value["contentData"] as JsonArray ?? [];
        var settingsData = value["settingsData"] as JsonArray ?? [];
        var expose = value["expose"] as JsonArray ?? [];
        var layoutRoot = value["layout"] as JsonObject ?? new JsonObject();
        var layout = layoutRoot[BlockListEditorAlias] as JsonArray ?? [];

        // Never double up if someone already added these block types by hand.
        if (contentData.Any(b => b?["contentTypeKey"]?.GetValue<string>() is { } k
            && (Guid.Parse(k) == faq.Key || Guid.Parse(k) == testimonial.Key)))
        {
            return true;
        }

        var imageRow = contentTypeService.Get("imageRow");
        var richTextRow = contentTypeService.Get("richTextRow");
        if (imageRow is null || richTextRow is null)
        {
            logger.LogWarning("Could not seed the demo Home page blocks: the Clean starter kit's row types are missing.");
            return false;
        }

        var images = SampleImageKeys.Where(k => mediaService.GetById(k) is not null).ToList();

        var blocks = new List<JsonObject>();
        void Add(JsonObject block) => blocks.Add(block);

        JsonObject Rich(string html) => Block(richTextRow.Key, ("richContent", RichTextEditorAlias, RichTextValue(html)));
        JsonObject Image(int index, string? caption) => Block(
            imageRow.Key,
            ("image", MediaPickerEditorAlias, JsonSerializer.Serialize(new[]
            {
                new { key = Guid.NewGuid(), mediaKey = images[index % images.Count], mediaTypeAlias = "Image", crops = Array.Empty<object>(), focalPoint = (object?)null },
            })),
            ("caption", TextBoxEditorAlias, caption ?? string.Empty));
        JsonObject Testimonial(string quote, string? author, string role) => Block(
            testimonial.Key,
            ("quote", TextAreaEditorAlias, quote),
            ("author", TextBoxEditorAlias, author ?? string.Empty),
            ("role", TextBoxEditorAlias, role));
        JsonObject Faq(string? heading, params (string Question, string? Answer)[] items) => Block(
            faq.Key,
            ("heading", TextBoxEditorAlias, heading ?? string.Empty),
            ("items", BlockListEditorAlias, FaqItems(faqItem.Key, items)));

        var withImages = images.Count > 0;

        Add(Rich("<h2>Why editors trust their content here</h2><p>Every page on this site is checked before it goes live. Missing descriptions, empty testimonials and unanswered questions are caught while you write, not after a visitor finds them.</p>"));
        Add(Testimonial(
            "Since we started checking pages before publishing, our meetup announcements stopped going out half finished. It takes a minute and saves us an embarrassing correction.",
            "Sofie Brandt",
            "Organiser, Aarhus Umbraco Meetup"));
        Add(Rich("<h2>Meet the community</h2><p>From small evening meetups to a full week at Codegarden, our events are where editors, developers and agencies swap what they have learned.</p>"));
        if (withImages)
        {
            Add(Image(0, "Chairs and lamps set up for the evening meetup in Copenhagen"));
        }

        Add(Faq(
            "Getting started",
            ("How do I add a new page?", "Open the Content section, right-click the parent page and choose Create. Pick the page type, give it a name and start writing."),
            ("Can I preview a page before it is public?", "Yes. Use Save and preview in the footer of the editor. The preview link works for anyone who is signed in to the backoffice."),
            ("Who can publish changes?", null),
            ("How do I undo a change?", "Open the Info app on the page and use the History list to roll back to an earlier version.")));
        Add(Rich("<h2>Upcoming events</h2><p>We run a meetup every first Thursday of the month, and the whole community gathers in Odense each June. Bring a colleague and a laptop.</p>"));
        if (withImages)
        {
            Add(Image(2, "The Codegarden keynote with a full house"));
        }

        Add(Testimonial(
            "I used to ask a colleague to proofread every landing page. Now the checks tell me what is missing and I fix it myself before anyone sees it.",
            null,
            "Developer, Copenhagen agency"));
        Add(Rich("<h2>Resources for editors</h2><p>Our guides cover writing for the web, working with images and keeping pages accessible. Each one is short and written for people who edit content every day.</p>"));
        if (withImages)
        {
            Add(Image(3, null));
        }

        Add(Faq(
            null,
            ("Do you offer training?", "We run a free two-hour introduction for new editors every quarter. Sign up on the Meetups page."),
            ("What should I do if I find a mistake?", "Edit the page and publish it again. Visitors see the new version straight away."),
            // Unanswered on purpose; the question must be answerable from general knowledge, as the AI declines to invent facts.
            ("Is Umbraco open source?", null)));
        Add(Rich("<h2>Sponsors</h2><p>The community is supported by agencies and companies across Denmark and Europe. Thank you for keeping our events free to attend.</p>"));
        Add(Testimonial(
            "Our municipality publishes notices every week. Having clear checks means a new colleague can cover for me without breaking the rules we have agreed on.",
            null,
            "Digital editor, Danish municipality"));
        Add(Rich("<h2>Accessibility matters</h2><p>Good alt text and clear headings help everyone, including people who use screen readers. The checks remind you when an image or heading needs attention.</p>"));
        if (withImages)
        {
            Add(Image(1, "Friends catching up between sessions at Codegarden"));
        }

        Add(Testimonial(
            "We rolled the checks out to forty editors in a week. Nobody needed a manual, because each message says what to fix and where.",
            null,
            "Head of digital, Nordic retailer"));
        Add(Rich("<h2>Join in</h2><p>Come to the next meetup, share a package you have built or help a newcomer with their first site. Everyone is welcome.</p>"));
        Add(Rich("<h2>Stay in touch</h2><p>Follow us on Mastodon and join the community Discord to hear about events first. We read everything you send.</p>"));

        foreach (var block in blocks)
        {
            var key = block["key"]!.GetValue<string>();
            contentData.Add(block);
            expose.Add(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null });
            layout.Add(new JsonObject { ["contentKey"] = key });
        }

        layoutRoot[BlockListEditorAlias] = layout;
        value["contentData"] = contentData;
        value["settingsData"] = settingsData;
        value["expose"] = expose;
        value["layout"] = layoutRoot;

        var wasPublished = home.Published;
        home.SetValue(BlocksPropertyAlias, value.ToJsonString());
        contentService.Save(home);
        if (wasPublished)
        {
            contentService.Publish(home, ["*"]);
        }

        return true;
    }

    private static JsonObject Block(Guid contentTypeKey, params (string Alias, string EditorAlias, object Value)[] values)
        => new()
        {
            ["contentTypeKey"] = contentTypeKey.ToString(),
            ["key"] = Guid.NewGuid().ToString(),
            ["values"] = new JsonArray(values.Select(v => (JsonNode)new JsonObject
            {
                ["editorAlias"] = v.EditorAlias,
                ["culture"] = null,
                ["segment"] = null,
                ["alias"] = v.Alias,
                ["value"] = v.Value is JsonNode node ? node : JsonValue.Create((string)v.Value),
            }).ToArray()),
        };

    private static string RichTextValue(string html)
        => new JsonObject
        {
            ["markup"] = html,
            ["blocks"] = new JsonObject
            {
                ["contentData"] = new JsonArray(),
                ["settingsData"] = new JsonArray(),
                ["expose"] = new JsonArray(),
                ["layout"] = new JsonObject(),
            },
        }.ToJsonString();

    private static JsonObject FaqItems(Guid faqItemKey, (string Question, string? Answer)[] items)
    {
        var contentData = new JsonArray();
        var expose = new JsonArray();
        var layout = new JsonArray();
        foreach (var (question, answer) in items)
        {
            var item = Block(
                faqItemKey,
                ("question", TextBoxEditorAlias, question),
                ("answer", TextAreaEditorAlias, answer ?? string.Empty));
            var key = item["key"]!.GetValue<string>();
            contentData.Add(item);
            expose.Add(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null });
            layout.Add(new JsonObject { ["contentKey"] = key });
        }

        return new JsonObject
        {
            ["contentData"] = contentData,
            ["settingsData"] = new JsonArray(),
            ["expose"] = expose,
            ["layout"] = new JsonObject { [BlockListEditorAlias] = layout },
        };
    }

    private static ContentCheckPolicyCheck RequiredProperty(string name, string propertyAlias, RequirementLevel level)
        => new()
        {
            CheckTypeAlias = "required-property",
            Name = name,
            RequirementLevel = level,
            Config = new ContentCheckConfig
            {
                Config = JsonSerializer.SerializeToElement(new { propertyAlias }),
            },
        };
}
