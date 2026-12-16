using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NUnit.Framework;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Extensions;
using Umbraco.Community.ContentChecks.Persistence;

namespace Umbraco.Community.ContentChecks.Tests.PersistenceIntegration;

// S1 AC4: a stored result keeps its criteria, against the real EF Core repository.
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public class CriterionResultsIntegrationTests : UmbracoIntegrationTest
{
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
    public async Task ReadingBackAStoredResult_ReturnsItsCriteriaUnchanged()
    {
        var contentKey = Guid.NewGuid();
        var elementKey = Guid.NewGuid();
        var criteria = new List<ContentCheckCriterionResult>
        {
            new()
            {
                Alias = "alt-present",
                Name = "Alt present",
                Status = ContentCheckStatus.Fail,
                Message = "2 images have no alt text.",
                Instruction = "Add alt text",
                Fixer = ContentCheckFixer.Both,
                Targets =
                [
                    new ContentCheckTarget
                    {
                        PropertyAlias = "body",
                        Culture = "da",
                        Path = [new ContentCheckLocationStep { PropertyAlias = "blocks", ElementKey = elementKey, Index = 2 }],
                        Element = new ContentCheckTargetElement { Locator = "img:nth-of-type(1)", Snippet = "<img src=\"a.jpg\">" },
                    },
                ],
            },
            new()
            {
                Alias = "alt-quality",
                Name = "Alt quality",
                Status = ContentCheckStatus.Pass,
                Message = "ok",
            },
        };

        await ResultService.ReplaceForContentAsync(
            contentKey,
            culture: null,
            segment: null,
            [
                new ContentCheckStoredResult
                {
                    ContentKey = contentKey,
                    Path = [],
                    CheckTypeAlias = "images",
                    CheckKey = Guid.NewGuid(),
                    Result = new ContentCheckResult
                    {
                        Status = ContentCheckStatus.Fail,
                        Message = "Images need work.",
                        Criteria = criteria,
                    },
                    RanAtUtc = DateTime.UtcNow,
                },
            ]);

        var stored = (await ResultService.GetByContentKeyAsync(contentKey)).Single();
        var read = stored.Result.Criteria!;

        Assert.Multiple(() =>
        {
            Assert.That(read, Has.Count.EqualTo(2));
            Assert.That(read[0].Alias, Is.EqualTo("alt-present"));
            Assert.That(read[0].Name, Is.EqualTo("Alt present"));
            Assert.That(read[0].Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.That(read[0].Message, Is.EqualTo("2 images have no alt text."));
            Assert.That(read[0].Instruction, Is.EqualTo("Add alt text"));
            Assert.That(read[0].Fixer, Is.EqualTo(ContentCheckFixer.Both));
            Assert.That(read[0].Targets, Has.Count.EqualTo(1));
            Assert.That(read[0].Targets[0].PropertyAlias, Is.EqualTo("body"));
            Assert.That(read[0].Targets[0].Culture, Is.EqualTo("da"));
            Assert.That(read[0].Targets[0].Path![0].ElementKey, Is.EqualTo(elementKey));
            Assert.That(read[0].Targets[0].Path![0].Index, Is.EqualTo(2));
            Assert.That(read[0].Targets[0].Element!.Locator, Is.EqualTo("img:nth-of-type(1)"));
            Assert.That(read[0].Targets[0].Element!.Snippet, Is.EqualTo("<img src=\"a.jpg\">"));
            Assert.That(read[1].Status, Is.EqualTo(ContentCheckStatus.Pass));
            Assert.That(read[1].Targets, Is.Empty);
        });
    }
}
