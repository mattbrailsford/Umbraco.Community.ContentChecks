using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

/// <summary>
/// <see cref="ContentCheckSnapshot.GetPropertyValues"/> and <see cref="ContentCheckSnapshot.GetName"/>
/// over a real, saved <c>IContent</c>: the unit suite only sees the in-memory snapshot.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class ContentCheckSnapshotPropertyValuesIntegrationTests : UmbracoIntegrationTest
{
    private IContentTypeService ContentTypeService => GetRequiredService<IContentTypeService>();

    private IContentService ContentService => GetRequiredService<IContentService>();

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
    public async Task GetPropertyValues_OverSavedContent_ListsEachPropertyWithItsEditorAndValue()
    {
        var snapshot = await CreateSnapshotAsync();

        var values = snapshot.GetPropertyValues(null, null);

        Assert.Multiple(() =>
        {
            var title = values.Single(v => v.Alias == "title");
            Assert.That(title.PropertyEditorAlias, Is.EqualTo("Umbraco.TextBox"));
            Assert.That(title.Value, Is.EqualTo("A real title"));
            Assert.That(title.Culture, Is.Null);

            var body = values.Single(v => v.Alias == "bodyText");
            Assert.That(body.PropertyEditorAlias, Is.EqualTo("Umbraco.RichText"));
            Assert.That(body.Value?.ToString(), Does.Contain("Some body"));
        });
    }

    [Test]
    public async Task GetPropertyValues_WithACultureOnAnInvariantProperty_StillReturnsTheInvariantValue()
    {
        var snapshot = await CreateSnapshotAsync();

        var title = snapshot.GetPropertyValues("en-US", null).Single(v => v.Alias == "title");

        Assert.Multiple(() =>
        {
            Assert.That(title.Value, Is.EqualTo("A real title"));
            Assert.That(title.Culture, Is.Null);
        });
    }

    [Test]
    public async Task GetName_OnInvariantContent_ReturnsTheNodeNameWhateverTheCulture()
    {
        var snapshot = await CreateSnapshotAsync();

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.GetName(null), Is.EqualTo("Home"));
            Assert.That(snapshot.GetName("en-US"), Is.EqualTo("Home"));
        });
    }

    private async Task<ContentCheckSnapshot> CreateSnapshotAsync()
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        var created = await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True);

        var content = ContentBuilder.CreateSimpleContent(pageType, "Home");
        content.SetValue("title", "A real title");
        content.SetValue("bodyText", "<p>Some body</p>");
        ContentService.Save(content);

        return new ContentCheckSnapshot(ContentService.GetById(content.Key)!);
    }
}
