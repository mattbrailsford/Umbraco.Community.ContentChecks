// ContentChecksMultilingualSeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On startup it adds a Danish language
// (if missing), a culture-variant "Multilingual FAQ page" document type holding a Block List of
// culture-variant "FAQ (multilingual)" blocks, a Required check on the block's answer, and one
// root page in English and Danish. In each language the block has an empty answer to a question
// answerable from general knowledge, so Suggest -> Apply on a nested variant field can be tried
// per language. The block list property is invariant (one shared layout); the block's heading and
// answer vary by culture, so each block value and expose entry carries its culture.
// It needs no AI keys. It only runs once (tracked in Umbraco's key-value store), so deleting the
// page or policy by hand sticks.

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

public class ContentChecksMultilingualSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksMultilingualSeedHandler>();
}

public class ContentChecksMultilingualSeedHandler(
    IContentTypeService contentTypeService,
    IDataTypeService dataTypeService,
    IContentService contentService,
    ILanguageService languageService,
    IShortStringHelper shortStringHelper,
    PropertyEditorCollection propertyEditors,
    IConfigurationEditorJsonSerializer configurationSerializer,
    IContentCheckPolicyService policyService,
    IKeyValueService keyValueService,
    ILogger<ContentChecksMultilingualSeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string DoneKey = "ContentChecks.Demo.MultilingualSeeded";
    private const string DanishIsoCode = "da";
    private const string ElementAlias = "faqMultilingual";
    private const string PageTypeAlias = "multilingualFaqPage";
    private const string BlocksPropertyAlias = "faqBlocks";
    private const string PolicyAlias = "demoFaqMultilingual";
    private const string BlockListEditorAlias = "Umbraco.BlockList";
    private const string TextBoxEditorAlias = "Umbraco.TextBox";
    private const string TextAreaEditorAlias = "Umbraco.TextArea";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is not null)
            {
                return;
            }

            await EnsureDanishAsync();
            var defaultIsoCode = await languageService.GetDefaultIsoCodeAsync();

            var element = await EnsureElementTypeAsync();
            var blockListDataType = await EnsureBlockListDataTypeAsync(element.Key);
            var pageType = await EnsurePageTypeAsync(blockListDataType);
            await SavePolicyAsync(element, ct);

            if (!contentService.GetRootContent().Any(c => c.ContentType.Key == pageType.Key))
            {
                var page = contentService.Create("Multilingual FAQ", Constants.System.Root, PageTypeAlias);
                page.SetCultureName("Multilingual FAQ", defaultIsoCode);
                page.SetCultureName("Flersproget FAQ", DanishIsoCode);
                page.SetValue(BlocksPropertyAlias, BlockListValue(element.Key, defaultIsoCode).ToJsonString());

                var result = contentService.Save(page);
                if (!result.Success)
                {
                    logger.LogWarning("Could not save the demo multilingual page: {Result}.", result.Result);
                    return;
                }

                contentService.Publish(page, [defaultIsoCode, DanishIsoCode]);
                logger.LogInformation("Seeded the demo multilingual FAQ page.");
            }

            keyValueService.SetValue(DoneKey, "true");
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the demo multilingual page.");
        }
    }

    private async Task EnsureDanishAsync()
    {
        if (await languageService.GetAsync(DanishIsoCode) is not null)
        {
            return;
        }

        var result = await languageService.CreateAsync(new Language(DanishIsoCode, "Danish"), Constants.Security.SuperUserKey);
        if (!result.Success)
        {
            throw new InvalidOperationException($"Could not create the Danish language: {result.Status}.");
        }
    }

    private async Task<IContentType> EnsureElementTypeAsync()
    {
        var existing = contentTypeService.Get(ElementAlias);
        if (existing is not null)
        {
            return existing;
        }

        var elementType = new ContentType(shortStringHelper, -1)
        {
            Alias = ElementAlias,
            Name = "FAQ (multilingual)",
            Icon = "icon-help",
            IsElement = true,
            Variations = ContentVariation.Culture,
        };
        elementType.AddPropertyGroup("content", "Content");
        await AddPropertyAsync(elementType, "heading", "Heading", Constants.DataTypes.Guids.TextstringGuid, ContentVariation.Culture);
        await AddPropertyAsync(elementType, "answer", "Answer", Constants.DataTypes.Guids.TextareaGuid, ContentVariation.Culture);

        var result = await contentTypeService.CreateAsync(elementType, Constants.Security.SuperUserKey);
        return result.Success
            ? contentTypeService.Get(ElementAlias)!
            : throw new InvalidOperationException($"Could not create element type '{ElementAlias}': {result.Result}.");
    }

    private async Task<IContentType> EnsurePageTypeAsync(IDataType blockListDataType)
    {
        var existing = contentTypeService.Get(PageTypeAlias);
        if (existing is not null)
        {
            return existing;
        }

        var pageType = new ContentType(shortStringHelper, -1)
        {
            Alias = PageTypeAlias,
            Name = "Multilingual FAQ page",
            Icon = "icon-globe",
            AllowedAsRoot = true,
            Variations = ContentVariation.Culture,
        };
        pageType.AddPropertyGroup("content", "Content");
        pageType.AddPropertyType(
            new PropertyType(shortStringHelper, blockListDataType)
            {
                Alias = BlocksPropertyAlias,
                Name = "FAQ blocks",
                Variations = ContentVariation.Nothing,
            },
            "content");

        var result = await contentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        return result.Success
            ? contentTypeService.Get(PageTypeAlias)!
            : throw new InvalidOperationException($"Could not create document type '{PageTypeAlias}': {result.Result}.");
    }

    private async Task AddPropertyAsync(
        ContentType type, string alias, string name, Guid dataTypeKey, ContentVariation variation)
    {
        var dataType = await dataTypeService.GetAsync(dataTypeKey)
            ?? throw new InvalidOperationException($"Data type {dataTypeKey} not found.");
        type.AddPropertyType(
            new PropertyType(shortStringHelper, dataType) { Alias = alias, Name = name, Variations = variation },
            "content");
    }

    private async Task<IDataType> EnsureBlockListDataTypeAsync(Guid elementKey)
    {
        const string name = "Multilingual FAQ blocks";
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
                        ["contentElementTypeKey"] = elementKey,
                        ["label"] = "${ heading }",
                    },
                },
            },
        };

        var result = await dataTypeService.CreateAsync(dataType, Constants.Security.SuperUserKey);
        return result.Success
            ? result.Result
            : throw new InvalidOperationException($"Could not create the '{name}' data type: {result.Status}.");
    }

    private async Task SavePolicyAsync(IContentType element, CancellationToken ct)
    {
        if (await policyService.GetPolicyByAliasAsync(PolicyAlias, ct) is not null)
        {
            return;
        }

        await policyService.SavePolicyAsync(
            new ContentCheckPolicy
            {
                Alias = PolicyAlias,
                Name = "FAQ (multilingual)",
                ContentTypeKey = element.Key,
                Checks =
                [
                    new ContentCheckPolicyCheck
                    {
                        CheckTypeAlias = "required-property",
                        Name = "FAQ answer required",
                        RequirementLevel = RequirementLevel.Mandatory,
                        Config = new ContentCheckConfig
                        {
                            Config = JsonSerializer.SerializeToElement(new { propertyAlias = "answer" }),
                        },
                    },
                ],
            },
            ct);
    }

    // One shared block whose heading and answer vary by culture: each value and expose entry names
    // its culture. The answers are empty on purpose; the question must be answerable from general
    // knowledge, as the AI declines to invent facts.
    private static JsonObject BlockListValue(Guid elementKey, string defaultIsoCode)
    {
        var key = Guid.NewGuid().ToString();
        JsonObject Value(string alias, string editorAlias, string culture, string value) => new()
        {
            ["editorAlias"] = editorAlias,
            ["culture"] = culture,
            ["segment"] = null,
            ["alias"] = alias,
            ["value"] = value,
        };

        var block = new JsonObject
        {
            ["contentTypeKey"] = elementKey.ToString(),
            ["key"] = key,
            ["values"] = new JsonArray(
                Value("heading", TextBoxEditorAlias, defaultIsoCode, "Is Umbraco open source?"),
                Value("answer", TextAreaEditorAlias, defaultIsoCode, string.Empty),
                Value("heading", TextBoxEditorAlias, DanishIsoCode, "Er Umbraco open source?"),
                Value("answer", TextAreaEditorAlias, DanishIsoCode, string.Empty)),
        };

        return new JsonObject
        {
            ["contentData"] = new JsonArray(block),
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(
                new JsonObject { ["contentKey"] = key, ["culture"] = defaultIsoCode, ["segment"] = null },
                new JsonObject { ["contentKey"] = key, ["culture"] = DanishIsoCode, ["segment"] = null }),
            ["layout"] = new JsonObject
            {
                [BlockListEditorAlias] = new JsonArray(new JsonObject { ["contentKey"] = key }),
            },
        };
    }
}
