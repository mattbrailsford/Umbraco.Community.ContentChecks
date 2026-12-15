using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Extensions;
using Umbraco.Community.ContentChecks.Persistence;

namespace Umbraco.Community.ContentChecks.Tests.PersistenceIntegration;

/// <summary>
/// A document's stored results are removed when it is deleted for good, and kept while it only sits
/// in the recycle bin, against the real EF Core repository.
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class DeletedContentResultsIntegrationTests : UmbracoIntegrationTest
{
    private IContentService ContentService => GetRequiredService<IContentService>();

    private IContentCheckResultService ResultService => GetRequiredService<IContentCheckResultService>();

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        builder.AddContentChecks();
        builder.AddContentChecksPersistence();
    }

    [SetUp]
    public async Task MigrateContentChecksSchema()
    {
        var connectionStrings = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var optionsBuilder = new DbContextOptionsBuilder<ContentChecksDbContext>();
        ContentChecksDbContext.ConfigureProvider(optionsBuilder, connectionStrings.ConnectionString, connectionStrings.ProviderName);
        await using var dbContext = new ContentChecksDbContext(optionsBuilder.Options);
        await dbContext.Database.MigrateAsync();
    }

    [Test]
    public async Task DeletingADocument_RemovesItsResults()
    {
        var (page, other) = await CreateTwoPagesWithResultsAsync();

        ContentService.Delete(page);

        Assert.Multiple(async () =>
        {
            Assert.That(await ResultService.GetByContentKeyAsync(page.Key), Is.Empty);
            Assert.That(await ResultService.GetByContentKeyAsync(other.Key), Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task TrashingADocument_KeepsItsResults()
    {
        var (page, _) = await CreateTwoPagesWithResultsAsync();

        ContentService.MoveToRecycleBin(page);

        Assert.That(await ResultService.GetByContentKeyAsync(page.Key), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task EmptyingTheRecycleBin_RemovesTheResultsOfTheTrashedBranch()
    {
        var (page, _) = await CreateTwoPagesWithResultsAsync();
        var pageType = await GetRequiredService<IContentTypeService>().GetAsync(page.ContentType.Key);
        var child = ContentBuilder.CreateSimpleContent(pageType!, "Child", page);
        ContentService.Save(child);
        await StoreResultAsync(child.Key);
        ContentService.MoveToRecycleBin(page);

        ContentService.EmptyRecycleBin();

        Assert.Multiple(async () =>
        {
            Assert.That(await ResultService.GetByContentKeyAsync(page.Key), Is.Empty);
            Assert.That(await ResultService.GetByContentKeyAsync(child.Key), Is.Empty);
        });
    }

    private async Task<(IContent Page, IContent Other)> CreateTwoPagesWithResultsAsync()
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        pageType.AllowedAsRoot = true;
        var created = await GetRequiredService<IContentTypeService>().CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True);

        var page = ContentBuilder.CreateSimpleContent(pageType, "Page");
        var other = ContentBuilder.CreateSimpleContent(pageType, "Other");
        ContentService.Save(page);
        ContentService.Save(other);
        await StoreResultAsync(page.Key);
        await StoreResultAsync(other.Key);
        return (page, other);
    }

    private Task StoreResultAsync(Guid contentKey) => ResultService.ReplaceForContentAsync(
        contentKey,
        culture: null,
        segment: null,
        [
            new ContentCheckStoredResult
            {
                ContentKey = contentKey,
                Path = [],
                CheckTypeAlias = "test",
                CheckKey = Guid.NewGuid(),
                Result = new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "ok" },
                RanAtUtc = DateTime.UtcNow,
            },
        ]);
}
