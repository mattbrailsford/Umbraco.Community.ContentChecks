using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Extensions;
using Umbraco.Community.ContentChecks.Persistence;

namespace Umbraco.Community.ContentChecks.Tests.PersistenceIntegration;

/// <summary>
/// Saving a page's results from several places at once (the background run's throttled workers,
/// a second "Check now") must wait its turn on SQLite, not fail with "database is locked".
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class ConcurrentResultSaveIntegrationTests : UmbracoIntegrationTest
{
    private IContentCheckResultService ResultService => GetRequiredService<IContentCheckResultService>();

    protected override void CustomTestSetup(IUmbracoBuilder builder)
    {
        builder.AddContentChecks();

        // The other integration tests run on the in-memory result store; this one needs the real
        // EF Core repository on the test's SQLite database.
        builder.AddContentChecksPersistence();
    }

    [SetUp]
    public async Task MigrateContentChecksSchema()
    {
        // The migration handler only runs on application start, which these tests don't do.
        var connectionStrings = GetRequiredService<IOptionsMonitor<ConnectionStrings>>().CurrentValue;
        var optionsBuilder = new DbContextOptionsBuilder<ContentChecksDbContext>();
        ContentChecksDbContext.ConfigureProvider(optionsBuilder, connectionStrings.ConnectionString, connectionStrings.ProviderName);
        await using var dbContext = new ContentChecksDbContext(optionsBuilder.Options);
        await dbContext.Database.MigrateAsync();
    }

    [Test]
    public async Task ReplaceForContent_SavingTheSamePageManyTimesAtOnce_AllSucceed()
    {
        var contentKey = Guid.NewGuid();

        await Task.WhenAll(Enumerable.Range(0, 12).Select(n => Task.Run(() =>
            ResultService.ReplaceForContentAsync(contentKey, culture: null, segment: null, BuildResults(contentKey, n)))));

        var stored = await ResultService.GetByContentKeyAsync(contentKey);
        Assert.That(stored, Has.Count.EqualTo(3));
    }

    [Test]
    public async Task DeleteByCulture_RemovesThatCulturesResultsAndKeepsTheRest()
    {
        var contentKey = Guid.NewGuid();
        await ResultService.ReplaceForContentAsync(contentKey, "en-US", segment: null, BuildResults(contentKey, 0, "en-US"));
        await ResultService.ReplaceForContentAsync(contentKey, "da-DK", segment: null, BuildResults(contentKey, 0, "da-DK"));

        await GetRequiredService<IContentCheckResultMaintenance>().DeleteByCultureAsync("da-DK");

        Assert.Multiple(async () =>
        {
            Assert.That(await ResultService.GetByContentKeyAsync(contentKey, "da-DK"), Is.Empty);
            Assert.That(await ResultService.GetByContentKeyAsync(contentKey, "en-US"), Has.Count.EqualTo(3));
        });
    }

    private static List<ContentCheckStoredResult> BuildResults(Guid contentKey, int n, string? culture = null) =>
        Enumerable.Range(0, 3).Select(i => new ContentCheckStoredResult
        {
            ContentKey = contentKey,
            Culture = culture,
            Path = [],
            CheckTypeAlias = "test",
            CheckKey = Guid.NewGuid(),
            Result = new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = $"run {n} check {i}" },
            RanAtUtc = DateTime.UtcNow,
        }).ToList();
}
