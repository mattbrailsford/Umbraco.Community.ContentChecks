// ContentChecksPricingPageSeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On startup it adds a second page of
// the Home document type, "Pricing demo", next to Home. Its content passes every Mandatory check
// in the demo policies, so only the AI rubric check ("Pricing in plain numbers", seeded by
// ContentChecksPolicySeed.cs) can fail: the page title isn't about pricing. On Home the
// rubric is skipped because blocking checks fail first. It needs the AI keys to run the rubric.
// It only runs once (tracked in Umbraco's key-value store), so deleting the page by hand sticks.

using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksPricingPageSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksPricingPageSeedHandler>();
}

public class ContentChecksPricingPageSeedHandler(
    IContentTypeService contentTypeService,
    IContentService contentService,
    IKeyValueService keyValueService,
    ILogger<ContentChecksPricingPageSeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string DoneKey = "ContentChecks.Demo.PricingPageSeeded";
    private const string PageName = "Pricing demo";
    private const string HomeAlias = "home";
    private const string BlockListEditorAlias = "Umbraco.BlockList";
    private const string TextBoxEditorAlias = "Umbraco.TextBox";
    private const string TextAreaEditorAlias = "Umbraco.TextArea";
    private const string RichTextEditorAlias = "Umbraco.RichText";

    public Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is not null)
            {
                return Task.CompletedTask;
            }

            var home = contentTypeService.Get(HomeAlias);
            var testimonial = contentTypeService.Get("testimonial");
            var faq = contentTypeService.Get("faq");
            var faqItem = contentTypeService.Get("faqItem");
            var richTextRow = contentTypeService.Get("richTextRow");
            if (home is null || testimonial is null || faq is null || faqItem is null || richTextRow is null)
            {
                // The Home page blocks seed hasn't made its block types yet; try again next start.
                logger.LogWarning("Could not seed the demo pricing page: the Home page types or block types are missing.");
                return Task.CompletedTask;
            }

            if (!contentService.GetRootContent().Any(c => c.Name == PageName))
            {
                var page = contentService.Create(PageName, Constants.System.Root, HomeAlias);
                page.SetValue("title", "Welcome to our community");
                page.SetValue("metaDescription", "Meetups, events and guides for people who build and edit Umbraco sites.");
                page.SetValue("metaKeywords", "umbraco, community, meetups, events");
                page.SetValue("contentRows", BlockListValue(
                    Block(richTextRow.Key, ("richContent", RichTextEditorAlias, RichTextValue("<h2>Come and say hello</h2><p>We meet every first Thursday of the month. Bring a colleague.</p>"))),
                    Block(testimonial.Key,
                        ("quote", TextAreaEditorAlias, "The checks tell me what is missing before anyone sees it."),
                        ("author", TextBoxEditorAlias, "Sofie Brandt"),
                        ("role", TextBoxEditorAlias, "Organiser, Aarhus Umbraco Meetup")),
                    Block(faq.Key,
                        ("heading", TextBoxEditorAlias, "Getting started"),
                        ("items", BlockListEditorAlias, BlockListValue(
                            Block(faqItem.Key,
                                ("question", TextBoxEditorAlias, "Do you offer training?"),
                                ("answer", TextAreaEditorAlias, "Yes, a free two-hour introduction for new editors every quarter."))))))
                    .ToJsonString());

                var result = contentService.Save(page);
                if (!result.Success)
                {
                    logger.LogWarning("Could not save the demo pricing page: {Result}.", result.Result);
                    return Task.CompletedTask;
                }

                contentService.Publish(page, ["*"]);
                logger.LogInformation("Seeded the demo '{Name}' page.", PageName);
            }

            keyValueService.SetValue(DoneKey, "true");
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the demo pricing page.");
        }

        return Task.CompletedTask;
    }

    private static JsonObject BlockListValue(params JsonObject[] blocks)
    {
        var keys = blocks.Select(b => b["key"]!.GetValue<string>()).ToList();
        return new JsonObject
        {
            ["contentData"] = new JsonArray(blocks.Select(b => (JsonNode)b).ToArray()),
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(keys
                .Select(k => (JsonNode)new JsonObject { ["contentKey"] = k, ["culture"] = null, ["segment"] = null })
                .ToArray()),
            ["layout"] = new JsonObject
            {
                [BlockListEditorAlias] = new JsonArray(keys
                    .Select(k => (JsonNode)new JsonObject { ["contentKey"] = k })
                    .ToArray()),
            },
        };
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
}
