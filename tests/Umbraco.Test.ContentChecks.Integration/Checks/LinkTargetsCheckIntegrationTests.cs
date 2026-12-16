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
using Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

/// <summary>
/// The Link targets check over a real, saved page whose pickers point at a deleted and a trashed page.
/// The check is built from DI services by hand: topic registration is not part of this test.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class LinkTargetsCheckIntegrationTests : UmbracoIntegrationTest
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
    public async Task Run_WithPickersAtADeletedAndATrashedPage_FailsTargetExistsAndTargetNotTrashed()
    {
        var contentService = GetRequiredService<IContentService>();
        var pageType = await CreatePageTypeAsync();

        var deleted = Save(contentService, pageType, "To delete");
        var trashed = Save(contentService, pageType, "To trash");
        var page = ContentBuilder.CreateSimpleContent(pageType, "Home");
        page.SetValue("pickedPage", $"umb://document/{deleted.Key:N}");
        page.SetValue("pickedLinks", $"[{{\"type\":\"document\",\"unique\":\"{trashed.Key}\"}}]");
        contentService.Save(page);

        contentService.Delete(deleted);
        contentService.MoveToRecycleBin(trashed);

        var result = await CreateCheck().EvaluateAsync(
            new ContentCheckContext { Content = new ContentCheckSnapshot(contentService.GetById(page.Key)!) },
            new ContentCheckConfig(),
            CancellationToken.None);

        var exists = result.Criteria!.Single(c => c.Alias == "target-exists");
        var notTrashed = result.Criteria!.Single(c => c.Alias == "target-not-trashed");
        Assert.Multiple(() =>
        {
            Assert.That(exists.Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.That(exists.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "pickedPage" }));
            Assert.That(notTrashed.Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.That(notTrashed.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "pickedLinks" }));
        });
    }

    private static IContent Save(IContentService contentService, IContentType type, string name)
    {
        var content = ContentBuilder.CreateSimpleContent(type, name);
        contentService.Save(content);
        return content;
    }

    private async Task<IContentType> CreatePageTypeAsync()
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        pageType.AddPropertyType(
            new PropertyType(GetRequiredService<IShortStringHelper>(), await CreateDataTypeAsync(Constants.PropertyEditors.Aliases.ContentPicker), "pickedPage") { Name = "Picked page" },
            "content",
            "Content");
        pageType.AddPropertyType(
            new PropertyType(GetRequiredService<IShortStringHelper>(), await CreateDataTypeAsync(Constants.PropertyEditors.Aliases.MultiUrlPicker), "pickedLinks") { Name = "Picked links" },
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

    private LinkTargetsCheck CreateCheck()
        => new(
            GetRequiredService<IContentCheckInfrastructure>(),
            new ContentCheckCriterionCollection(() =>
                [new TargetExistsCriterion(), new TargetNotTrashedCriterion(), new TargetPublishedCriterion()]),
            GetRequiredService<IContentCheckPhraseLists>(),
            GetRequiredService<ContentCheckFieldReader>(),
            GetRequiredService<IContentTypeService>(),
            GetRequiredService<ILanguageService>(),
            GetRequiredService<IContentService>(),
            GetRequiredService<IMediaService>(),
            NullLogger<LinkTargetsCheck>.Instance);
}
