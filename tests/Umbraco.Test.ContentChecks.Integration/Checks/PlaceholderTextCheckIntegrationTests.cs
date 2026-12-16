using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

/// <summary>
/// The Placeholder text check over a real, saved page whose Textarea and Rich Text hold dummy text.
/// The check is built from DI services by hand: topic registration is not part of this test.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class PlaceholderTextCheckIntegrationTests : UmbracoIntegrationTest
{
    protected override void CustomTestSetup(IUmbracoBuilder builder) => builder.AddContentChecks();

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

    [Test]
    public async Task Run_WithLoremIpsumInATextareaAndCleanRichText_FailsNoPlaceholderOnTheTextarea()
    {
        var contentService = GetRequiredService<IContentService>();
        var pageType = await CreatePageTypeAsync();

        var page = ContentBuilder.CreateSimpleContent(pageType, "Home");
        page.SetValue("intro", "Lorem ipsum dolor sit amet");
        page.SetValue("body", "<p>Welcome</p>");
        contentService.Save(page);

        var result = await CreateCheck().EvaluateAsync(
            new ContentCheckContext { Content = new ContentCheckSnapshot(contentService.GetById(page.Key)!) },
            new ContentCheckConfig(),
            CancellationToken.None);

        var criterion = result.Criteria!.Single(c => c.Alias == "no-placeholder");
        Assert.Multiple(() =>
        {
            Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.That(criterion.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "intro" }));
        });
    }

    private async Task<IContentType> CreatePageTypeAsync()
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        pageType.AddPropertyType(
            new PropertyType(GetRequiredService<IShortStringHelper>(), await CreateDataTypeAsync(Constants.PropertyEditors.Aliases.TextArea), "intro") { Name = "Intro" },
            "content",
            "Content");
        pageType.AddPropertyType(
            new PropertyType(GetRequiredService<IShortStringHelper>(), await CreateDataTypeAsync(Constants.PropertyEditors.Aliases.RichText), "body") { Name = "Body" },
            "content",
            "Content");

        var created = await GetRequiredService<IContentTypeService>().CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True);
        return pageType;
    }

    private async Task<IDataType> CreateDataTypeAsync(string editorAlias)
    {
        var dataType = new DataType(
            GetRequiredService<PropertyEditorCollection>()[editorAlias]!,
            GetRequiredService<IConfigurationEditorJsonSerializer>())
        {
            Name = editorAlias,
        };
        var created = await GetRequiredService<IDataTypeService>().CreateAsync(dataType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True);
        return created.Result!;
    }

    private PlaceholderTextCheck CreateCheck()
        => new(
            GetRequiredService<IContentCheckInfrastructure>(),
            new ContentCheckCriterionCollection(() => [new NoPlaceholderCriterion()]),
            GetRequiredService<IContentCheckPhraseLists>(),
            GetRequiredService<ContentCheckFieldReader>(),
            GetRequiredService<IContentTypeService>(),
            GetRequiredService<ILanguageService>(),
            NullLogger<PlaceholderTextCheck>.Instance);
}
