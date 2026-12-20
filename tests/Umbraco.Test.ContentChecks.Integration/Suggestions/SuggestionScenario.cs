using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Builders.Extensions;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// A booted test site with the package's Core registered, for the suggestion specs that go through
/// the DI-resolved <c>IContentCheckSuggestionService</c> and <c>IContentCheckResolutionService</c>.
/// </summary>
/// <remarks>
/// Core registers no suggestion writer. Specs that need one return a scripted fake
/// <c>IContentCheckSuggestionWriter</c> from <c>RegisteredWriter</c>; the AI project's real writer is
/// wired in the Unit project's AI registration spec (this project doesn't reference the AI project).
/// </remarks>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public abstract class SuggestionScenario : UmbracoIntegrationTest
{
    protected IContentTypeService ContentTypeService => GetRequiredService<IContentTypeService>();

    protected IContentService ContentService => GetRequiredService<IContentService>();

    protected IContentCheckPolicyService PolicyService => GetRequiredService<IContentCheckPolicyService>();

    protected IContentCheckEvaluationService EvaluationService => GetRequiredService<IContentCheckEvaluationService>();

    /// <summary>
    /// The resolution service as its concrete type, to reach the internal overload that takes a value
    /// override (the interface is unchanged).
    /// </summary>
    private protected ContentCheckResolutionService ResolutionService
        => (ContentCheckResolutionService)GetRequiredService<IContentCheckResolutionService>();

    /// <summary>The saved page the scenario arranged.</summary>
    protected IContent Page { get; private set; } = null!;

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        builder.AddContentChecks();
        builder.ContentChecks().Add<ContainsTextCheck>().Add<AtMostCharactersCheck>().Add<FakeImageAltTextCheck>().Add<MeteredContainsTextCheck>();
        if (RegisteredWriter is { } writer)
        {
            builder.Services.AddSingleton(writer);
        }
    }

    /// <summary>
    /// The writer to register in the booted site, as a site's own package would. None by default, as
    /// Core registers none.
    /// </summary>
    private protected virtual IContentCheckSuggestionWriter? RegisteredWriter => null;

    /// <summary>
    /// The suggestion service with the given writer (or none), built from the booted site's services.
    /// </summary>
    private protected ContentCheckSuggestionService CreateSuggestionService(IContentCheckSuggestionWriter? writer)
        => new(
            new ContentCheckFieldLocator(
                GetRequiredService<ContentCheckElementSourceCollection>(),
                GetRequiredService<IContentTypeService>(),
                GetRequiredService<IPropertyEditorSchemaService>(),
                GetRequiredService<ILanguageService>()),
            new ContentCheckOpenProblemFinder(
                GetRequiredService<IContentCheckResolutionService>(),
                ResolutionService,
                GetRequiredService<IContentCheckRunner>(),
                GetRequiredService<IContentCheckResultService>()),
            writer);

    /// <summary>A Metered check that fails unless the property's value contains <paramref name="text"/>.</summary>
    protected static ContentCheckPolicyCheck MeteredContains(string propertyAlias, string text, RequirementLevel level = RequirementLevel.Recommended)
        => new()
        {
            CheckTypeAlias = MeteredContainsTextCheck.CheckAlias,
            Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias, text }) },
            RequirementLevel = level,
        };

    /// <summary>A check that fails unless the property's value contains <paramref name="text"/>.</summary>
    protected static ContentCheckPolicyCheck Contains(string propertyAlias, string text, RequirementLevel level = RequirementLevel.Recommended)
        => new()
        {
            CheckTypeAlias = ContainsTextCheck.CheckAlias,
            Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias, text }) },
            RequirementLevel = level,
        };

    /// <summary>A check that fails when the property's value is over <paramref name="max"/> characters.</summary>
    protected static ContentCheckPolicyCheck AtMost(string propertyAlias, int max, RequirementLevel level = RequirementLevel.Recommended)
        => new()
        {
            CheckTypeAlias = AtMostCharactersCheck.CheckAlias,
            Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias, max }) },
            RequirementLevel = level,
        };

    // Umbraco.Cms.Tests.Integration's own GlobalSetupTeardown doesn't run for this assembly, so the
    // SQLite test database settings are given here, as in the package's other integration tests.
    protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder)
    {
        base.SetUpTestConfiguration(configBuilder);
        configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tests:Database:DatabaseType"] = "Sqlite",
            ["Tests:Database:PrepareThreadCount"] = "1",
            ["Tests:Database:SchemaDatabaseCount"] = "1",
            ["Tests:Database:EmptyDatabasesCount"] = "1",
        });
    }

    /// <summary>
    /// A saved "Home" page of the simple test page type (Textbox <c>title</c>, Rich Text
    /// <c>bodyText</c>, Textbox <c>author</c>), with one policy holding the given checks.
    /// </summary>
    protected async Task CreatePageAsync(string? title, params ContentCheckPolicyCheck[] checks)
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        var created = await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, "Setup failed: the page type wasn't created.");

        await PolicyService.SavePolicyAsync(new ContentCheckPolicy
        {
            Alias = "suggestion-policy",
            Name = "Suggestion policy",
            ContentTypeKey = pageType.Key,
            Checks = checks,
        });

        var content = ContentBuilder.CreateSimpleContent(pageType, "Home");
        content.SetValue("title", title);
        ContentService.Save(content);
        Page = content;
    }

    /// <summary>
    /// A saved "Home" page of a culture-variant copy of the simple page type (every property varies by
    /// culture), with en-US and da-DK each holding the given title, and one policy holding the given checks.
    /// </summary>
    protected async Task CreateVariantPageAsync(string? title, params ContentCheckPolicyCheck[] checks)
    {
        var created = await GetRequiredService<ILanguageService>()
            .CreateAsync(new LanguageBuilder().WithCultureInfo("da-DK").Build(), Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, "Setup failed: the language wasn't created.");

        var pageType = ContentTypeBuilder.CreateSimpleContentType("variantPage", "Variant page");
        pageType.Variations = ContentVariation.Culture;
        foreach (var propertyType in pageType.PropertyTypes)
        {
            propertyType.Variations = ContentVariation.Culture;
        }

        var createdType = await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(createdType.Success, Is.True, "Setup failed: the page type wasn't created.");

        await PolicyService.SavePolicyAsync(new ContentCheckPolicy
        {
            Alias = "variant-policy",
            Name = "Variant policy",
            ContentTypeKey = pageType.Key,
            Checks = checks,
        });

        var content = ContentBuilder.CreateSimpleContent(pageType, "Home", culture: "en-US");
        content.SetCultureName("Home", "en-US");
        content.SetCultureName("Hjem", "da-DK");
        content.SetValue("title", title, "en-US");
        content.SetValue("title", title, "da-DK");
        ContentService.Save(content);
        Page = content;
    }

    /// <summary>Runs every check on the saved page and stores the results, as Run checks does.</summary>
    protected async Task StoreResultsAsync(string? culture = null)
    {
        var report = await EvaluationService.EvaluateAsync(Page, culture);
        var ranAtUtc = DateTime.UtcNow;
        await GetRequiredService<IContentCheckResultService>().ReplaceForContentAsync(
            Page.Key,
            culture,
            null,
            report.Entries.Select(e => new ContentCheckStoredResult
            {
                ContentKey = Page.Key,
                ContentStamp = report.ContentStamp,
                Path = e.Path,
                CheckTypeAlias = e.Entry.CheckTypeAlias,
                CheckKey = e.Entry.CheckKey,
                Result = e.Entry.Result,
                RanAtUtc = ranAtUtc,
            }).ToList());
    }

    /// <summary>A required-property check on <paramref name="propertyAlias"/> at the given level.</summary>
    protected static ContentCheckPolicyCheck RequiredProperty(string propertyAlias, RequirementLevel level = RequirementLevel.Mandatory)
        => new()
        {
            CheckTypeAlias = "required-property",
            Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias }) },
            RequirementLevel = level,
        };

    /// <summary>
    /// Runs one resolved target's checks through the real runner, as a trial run, and returns the entries.
    /// </summary>
    protected async Task<IReadOnlyList<ContentCheckReportEntry>> RunTargetAsync(ContentCheckResolvedTarget target, bool isTrial = true)
    {
        var report = await GetRequiredService<IContentCheckRunner>().RunAsync(
            new ContentCheckRunRequest
            {
                Content = target.Snapshot,
                Checks = target.PolicyMatches.SelectMany(m => m.Checks).ToList(),
                IsTrial = isTrial,
            },
            CancellationToken.None);
        return report.Entries;
    }

    /// <summary>
    /// A saved page of a page type whose <c>contentRows</c> Block List holds one FAQ block whose
    /// <c>items</c> Block List holds one FAQ item with an empty <c>answer</c>, with a required-answer
    /// check on the FAQ item type's policy. Sets <see cref="Page"/>, <see cref="FaqItemKey"/> and
    /// <see cref="FaqItemTypeKey"/>.
    /// </summary>
    protected async Task CreateFaqPageAsync()
    {
        var dataTypeService = GetRequiredService<IDataTypeService>();
        var editors = GetRequiredService<PropertyEditorCollection>();
        var serializer = GetRequiredService<IConfigurationEditorJsonSerializer>();

        async Task<IDataType> CreateBlockListAsync(string name, Guid elementTypeKey)
        {
            var dataType = new DataType(editors[Constants.PropertyEditors.Aliases.BlockList], serializer)
            {
                ConfigurationData = new Dictionary<string, object>
                {
                    ["blocks"] = new BlockListConfiguration.BlockConfiguration[] { new() { ContentElementTypeKey = elementTypeKey } },
                },
                Name = name,
                DatabaseType = ValueStorageType.Ntext,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await dataTypeService.CreateAsync(dataType, Constants.Security.SuperUserKey);
            return dataType;
        }

        IContentType Element(string alias, string propertyAlias, int dataTypeId, string editorAlias) => new ContentTypeBuilder()
            .WithAlias(alias)
            .WithName(alias)
            .WithIsElement(true)
            .AddPropertyType()
            .WithAlias(propertyAlias)
            .WithName(propertyAlias)
            .WithDataTypeId(dataTypeId)
            .WithPropertyEditorAlias(editorAlias)
            .WithValueStorageType(editorAlias == Constants.PropertyEditors.Aliases.TextBox ? ValueStorageType.Nvarchar : ValueStorageType.Ntext)
            .Done()
            .Build();

        var faqItemType = Element("faqItem", "answer", Constants.DataTypes.Textbox, Constants.PropertyEditors.Aliases.TextBox);
        await ContentTypeService.CreateAsync(faqItemType, Constants.Security.SuperUserKey);

        var itemsDataType = await CreateBlockListAsync("FAQ items", faqItemType.Key);
        var faqType = Element("faq", "items", itemsDataType.Id, Constants.PropertyEditors.Aliases.BlockList);
        await ContentTypeService.CreateAsync(faqType, Constants.Security.SuperUserKey);

        var rowsDataType = await CreateBlockListAsync("Content rows", faqType.Key);
        FaqTypeKey = faqType.Key;
        FaqItemTypeKey = faqItemType.Key;
        var pageType = new ContentTypeBuilder()
            .WithAlias("faqPage")
            .WithName("FAQ page")
            .AddPropertyType()
            .WithAlias("contentRows")
            .WithName("Content rows")
            .WithDataTypeId(rowsDataType.Id)
            .Done()
            .Build();
        var created = await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, "Setup failed: the FAQ page type wasn't created.");

        await PolicyService.SavePolicyAsync(new ContentCheckPolicy
        {
            Alias = "faq-item-policy",
            Name = "FAQ item policy",
            ContentTypeKey = faqItemType.Key,
            Checks = [RequiredProperty("answer")],
        });

        var content = new ContentBuilder().WithContentType(pageType).WithName("FAQ").Build();
        content.SetValue("contentRows", ContentRowsWithAnAnswer(string.Empty));
        ContentService.Save(content);
        Page = content;
    }

    /// <summary>The variant FAQ block's key in <see cref="VariantBlocksValue"/>.</summary>
    protected Guid VariantBlockKey { get; } = Guid.Parse("00000000-0000-0000-0000-0000000000a1");

    /// <summary>
    /// A saved culture-variant page (en-US and da-DK) whose invariant <c>faqBlocks</c> Block List holds one
    /// block of a culture-variant element type (variant <c>heading</c> and <c>answer</c>), with a required-answer
    /// check on that element type's policy. Both languages have an empty answer. Sets <see cref="Page"/>.
    /// </summary>
    protected async Task CreateVariantBlockPageAsync()
    {
        var created = await GetRequiredService<ILanguageService>()
            .CreateAsync(new LanguageBuilder().WithCultureInfo("da-DK").Build(), Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, "Setup failed: the language wasn't created.");

        var dataTypeService = GetRequiredService<IDataTypeService>();
        var elementType = new ContentTypeBuilder()
            .WithAlias("faqVariant")
            .WithName("FAQ variant")
            .WithIsElement(true)
            .AddPropertyType()
            .WithAlias("heading")
            .WithName("Heading")
            .WithDataTypeId(Constants.DataTypes.Textbox)
            .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
            .WithValueStorageType(ValueStorageType.Nvarchar)
            .Done()
            .AddPropertyType()
            .WithAlias("answer")
            .WithName("Answer")
            .WithDataTypeId(Constants.DataTypes.Textbox)
            .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
            .WithValueStorageType(ValueStorageType.Nvarchar)
            .Done()
            .Build();
        elementType.Variations = ContentVariation.Culture;
        foreach (var propertyType in elementType.PropertyTypes)
        {
            propertyType.Variations = ContentVariation.Culture;
        }

        Assert.That((await ContentTypeService.CreateAsync(elementType, Constants.Security.SuperUserKey)).Success, Is.True, "Setup failed: the element type wasn't created.");
        VariantBlockTypeKey = elementType.Key;

        var blockList = new DataType(GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.BlockList], GetRequiredService<IConfigurationEditorJsonSerializer>())
        {
            ConfigurationData = new Dictionary<string, object>
            {
                ["blocks"] = new BlockListConfiguration.BlockConfiguration[] { new() { ContentElementTypeKey = elementType.Key } },
            },
            Name = "Variant FAQ blocks",
            DatabaseType = ValueStorageType.Ntext,
            ParentId = Constants.System.Root,
            CreateDate = DateTime.UtcNow,
        };
        await dataTypeService.CreateAsync(blockList, Constants.Security.SuperUserKey);

        var pageType = new ContentTypeBuilder()
            .WithAlias("variantFaqPage")
            .WithName("Variant FAQ page")
            .AddPropertyType()
            .WithAlias("faqBlocks")
            .WithName("FAQ blocks")
            .WithDataTypeId(blockList.Id)
            .Done()
            .Build();
        pageType.Variations = ContentVariation.Culture;
        Assert.That((await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey)).Success, Is.True, "Setup failed: the page type wasn't created.");

        await PolicyService.SavePolicyAsync(new ContentCheckPolicy
        {
            Alias = "variant-faq-policy",
            Name = "Variant FAQ policy",
            ContentTypeKey = elementType.Key,
            Checks = [RequiredProperty("answer")],
        });

        var content = new ContentBuilder().WithContentType(pageType).WithName("FAQ").Build();
        content.SetCultureName("FAQ", "en-US");
        content.SetCultureName("FAQ da", "da-DK");
        content.SetValue("faqBlocks", VariantBlocksValue);
        ContentService.Save(content);
        Page = content;
    }

    /// <summary>The variant FAQ element type's key.</summary>
    protected Guid VariantBlockTypeKey { get; private set; }

    /// <summary>
    /// The <c>faqBlocks</c> value: one block whose heading and answer are stored once per language, with an
    /// expose entry per language. The answers are empty.
    /// </summary>
    protected string VariantBlocksValue
    {
        get
        {
            static JsonObject Value(string alias, string culture, string text)
                => new() { ["alias"] = alias, ["value"] = text, ["culture"] = culture, ["segment"] = null };

            return new JsonObject
            {
                ["layout"] = new JsonObject
                {
                    [Constants.PropertyEditors.Aliases.BlockList] = new JsonArray(new JsonObject { ["contentKey"] = VariantBlockKey }),
                },
                ["contentData"] = new JsonArray(new JsonObject
                {
                    ["key"] = VariantBlockKey,
                    ["contentTypeKey"] = VariantBlockTypeKey,
                    ["values"] = new JsonArray(
                        Value("heading", "en-US", "Is Umbraco open source?"),
                        Value("answer", "en-US", string.Empty),
                        Value("heading", "da-DK", "Er Umbraco open source?"),
                        Value("answer", "da-DK", string.Empty)),
                }),
                ["settingsData"] = new JsonArray(),
                ["expose"] = new JsonArray(
                    new JsonObject { ["contentKey"] = VariantBlockKey, ["culture"] = "en-US", ["segment"] = null },
                    new JsonObject { ["contentKey"] = VariantBlockKey, ["culture"] = "da-DK", ["segment"] = null }),
            }.ToJsonString();
        }
    }

    /// <summary>The key of the FAQ item block in every value <see cref="ContentRowsWithAnAnswer"/> builds.</summary>
    protected Guid FaqItemKey { get; } = Guid.NewGuid();

    /// <summary>The FAQ item element type's key.</summary>
    protected Guid FaqItemTypeKey { get; private set; }

    /// <summary>The FAQ block element type's key.</summary>
    protected Guid FaqTypeKey { get; private set; }

    /// <summary>
    /// A Content Rows Block List value: one FAQ block, holding a FAQ items Block List with one FAQ
    /// item whose answer is <paramref name="answer"/>.
    /// </summary>
    protected string ContentRowsWithAnAnswer(string answer)
    {
        var faqKey = Guid.Parse("00000000-0000-0000-0000-0000000000f1");
        return BlockList(
            faqKey,
            FaqTypeKey,
            ("items", BlockList(FaqItemKey, FaqItemTypeKey, ("answer", answer))));
    }

    private static string BlockList(Guid key, Guid contentTypeKey, (string Alias, string Value) value)
        => new JsonObject
        {
            ["layout"] = new JsonObject
            {
                [Constants.PropertyEditors.Aliases.BlockList] = new JsonArray(new JsonObject { ["contentKey"] = key }),
            },
            ["contentData"] = new JsonArray(new JsonObject
            {
                ["key"] = key,
                ["contentTypeKey"] = contentTypeKey,
                ["values"] = new JsonArray(new JsonObject
                {
                    ["alias"] = value.Alias,
                    ["value"] = value.Value,
                    ["culture"] = null,
                    ["segment"] = null,
                }),
            }),
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(new JsonObject { ["contentKey"] = key, ["culture"] = null, ["segment"] = null }),
        }.ToJsonString();
}
