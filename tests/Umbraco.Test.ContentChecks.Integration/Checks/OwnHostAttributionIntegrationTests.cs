using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

/// <summary>
/// The Link text check through the real runner and attribution builder, over a page whose rendered
/// markup has an absolute address on the site's own host and whose field stores the relative one.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class OwnHostAttributionIntegrationTests : UmbracoIntegrationTest
{
    private const string FetchedPageUrl = "https://fetched.example/home/";

    private static string _html = string.Empty;

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        builder.AddContentChecks();
        builder.Services.AddUnique<IContentCheckMarkupProvider, FakeMarkupProvider>();
    }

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

    // When the link's host is a domain assigned to the page's root
    [Test]
    public async Task AbsoluteHrefOnAnAssignedDomainIsAttributedToTheField()
    {
        _html = """<main><a href="https://MYSITE.example:443/pricing/"></a></main>""";

        var targets = await RunAsync(assignedDomain: "mysite.example");

        Assert.That(targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "cta" }));
    }

    // When the link's host is the host the page was fetched from
    [Test]
    public async Task AbsoluteHrefOnTheFetchedPagesHostIsAttributedToTheField()
    {
        _html = """<main><a href="//fetched.example/pricing/"></a></main>""";

        var targets = await RunAsync(assignedDomain: null);

        Assert.That(targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "cta" }));
    }

    // When the link goes to another host, so it can't be the editor's relative one
    [Test]
    public async Task AbsoluteHrefOnAnotherHostIsNotAttributedToTheField()
    {
        _html = """<main><a href="https://other.example/pricing/"></a></main>""";

        var targets = await RunAsync(assignedDomain: "mysite.example");

        Assert.That(targets.Select(t => t.PropertyAlias), Has.None.EqualTo("cta"));
    }

    private async Task<IReadOnlyList<ContentCheckTarget>> RunAsync(string? assignedDomain)
    {
        var contentService = GetRequiredService<IContentService>();
        var pageType = await CreatePageTypeAsync();
        var page = ContentBuilder.CreateSimpleContent(pageType, "Home");
        page.SetValue("cta", "[{\"type\":\"external\",\"url\":\"/pricing/\"}]");
        contentService.Save(page);

        if (assignedDomain is not null)
        {
            var updated = await GetRequiredService<IDomainService>().UpdateDomainsAsync(
                page.Key,
                new DomainsUpdateModel { DefaultIsoCode = "en-US", Domains = [new DomainModel { DomainName = assignedDomain, IsoCode = "en-US" }] });
            Assert.That(updated.Success, Is.True);
        }

        var check = GetRequiredService<ContentCheckCollection>().Single(c => c.Alias == "links");
        var report = await GetRequiredService<IContentCheckRunner>().RunAsync(
            new ContentCheckRunRequest
            {
                Content = new ContentCheckSnapshot(contentService.GetById(page.Key)!),
                Checks = [new ResolvedContentCheck { CheckKey = Guid.NewGuid(), CheckType = check, Config = new ContentCheckConfig() }],
            },
            CancellationToken.None);

        return report.Entries.Single().Result.Criteria!
            .Where(c => c.Alias == "has-text")
            .SelectMany(c => c.Targets)
            .ToList();
    }

    private async Task<IContentType> CreatePageTypeAsync()
    {
        var dataType = new DataType(
            GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.MultiUrlPicker]!,
            GetRequiredService<IConfigurationEditorJsonSerializer>())
        {
            Name = "Links",
        };
        var dataTypeCreated = await GetRequiredService<IDataTypeService>().CreateAsync(dataType, Constants.Security.SuperUserKey);
        Assert.That(dataTypeCreated.Success, Is.True);

        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        pageType.AddPropertyType(
            new PropertyType(GetRequiredService<IShortStringHelper>(), dataTypeCreated.Result!, "cta") { Name = "Call to action" },
            "content",
            "Content");
        var created = await GetRequiredService<IContentTypeService>().CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True);
        return pageType;
    }

    private sealed class FakeMarkupProvider : IContentCheckMarkupProvider
    {
        public Task<ContentCheckMarkupResult> GetMarkupAsync(ContentCheckMarkupRequest request, CancellationToken cancellationToken)
            => Task.FromResult(new ContentCheckMarkupResult { Success = true, Html = _html, Url = FetchedPageUrl });
    }
}
