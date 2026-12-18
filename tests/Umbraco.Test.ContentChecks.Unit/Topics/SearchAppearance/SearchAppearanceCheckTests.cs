using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;
using Umbraco.Community.ContentChecks.Tests.Unit.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.SearchAppearance;

// S9: Search appearance
public class SearchAppearanceCheckTests
{
    private const string GoodDescription = "A description that is comfortably long enough to say something useful about this page.";

    public class HappyPath
    {
        // AC1. Given a page with an empty `<title>`
        [TestFixture]
        public class GivenNoTitle
        {
            // When Search appearance runs
            [Test]
            public async Task TitlePresentFail()
            {
                var result = await Run("<title></title>");

                Assert.That(Criterion(result, "title-present").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC2. Given a page titled "Forside" on a `da-DK` page
        [TestFixture]
        public class GivenBoilerplateTitle
        {
            // When Search appearance runs
            [Test]
            public async Task TitleNotBoilerplateWarn()
            {
                var result = await Run("<title>Forside</title>", culture: "da-DK");

                Assert.That(Criterion(result, "title-not-boilerplate").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC3. Given a page whose title equals the site name
        [TestFixture]
        public class GivenTitleIsOnlyTheSiteName
        {
            // When Search appearance runs
            [Test]
            public async Task TitleNotBoilerplateWarn()
            {
                var result = await Run("<title>Acme Chairs</title>", siteName: "Acme Chairs");

                Assert.That(Criterion(result, "title-not-boilerplate").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        [TestFixture]
        public class GivenTitleIsTheDeclaredSiteName
        {
            [Test]
            public async Task TitleNotBoilerplateWarn()
            {
                var result = await Run("<title>Tom &amp; Jerry</title><meta property=\"og:site_name\" content=\"Tom &amp; Jerry\">");

                Assert.That(Criterion(result, "title-not-boilerplate").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC4. Given a title of 61 characters after decoding `&amp;`, and the default maximum of 60
        [TestFixture]
        public class GivenLongTitle
        {
            // When Search appearance runs
            [Test]
            public async Task TitleLengthWarn()
            {
                // 57 letters + " & b" is 61 characters decoded, but 65 as written.
                var result = await Run($"<title>{new string('a', 57)} &amp; b</title>");

                Assert.That(Criterion(result, "title-length").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            [Test]
            public async Task TitleOfSixtyDecodedCharactersPasses()
            {
                var result = await Run($"<title>{new string('a', 56)} &amp; b</title>");

                Assert.That(Criterion(result, "title-length").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC5. Given the title "Chairs, chairs and more chairs | Chairs"
        [TestFixture]
        public class GivenRepetitiveTitle
        {
            // When Search appearance runs
            [Test]
            public async Task TitleNotRepetitiveWarn()
            {
                var result = await Run("<title>Chairs, chairs and more chairs | Chairs</title>");

                Assert.That(Criterion(result, "title-not-repetitive").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC6. Given a page with no `<meta name="description">`
        [TestFixture]
        public class GivenNoDescription
        {
            // When Search appearance runs
            [Test]
            public async Task DescriptionPresentWarn()
            {
                var result = await Run("<title>Chairs</title>");

                Assert.That(Criterion(result, "description-present").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC7. Given a description of 69 characters and the default minimum of 70
        [TestFixture]
        public class GivenShortDescription
        {
            // When Search appearance runs
            [Test]
            public async Task DescriptionLengthWarn()
            {
                var result = await Run($"<meta name=\"description\" content=\"{new string('a', 69)}\">");

                Assert.That(Criterion(result, "description-length").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            [Test]
            public async Task DescriptionOfSeventyCharactersPasses()
            {
                var result = await Run($"<meta name=\"description\" content=\"{new string('a', 70)}\">");

                Assert.That(Criterion(result, "description-length").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC8. Given `<meta name="robots" content="noindex">`
        [TestFixture]
        public class GivenHiddenFromSearch
        {
            // When Search appearance runs
            [Test]
            public async Task NotHiddenFail()
            {
                var result = await Run("<meta name=\"robots\" content=\"noindex\">");

                Assert.That(Criterion(result, "not-hidden").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            [Test]
            public async Task NoneCountsAsNoindex()
            {
                var result = await Run("<meta name=\"robots\" content=\"none\">");

                Assert.That(Criterion(result, "not-hidden").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC9. Given a stored config from before "Expect noindex" was removed, and a `noindex` robots tag
        [TestFixture]
        public class GivenOldExpectNoindexConfig
        {
            // When Search appearance runs
            [Test]
            public async Task NotHiddenStillFails()
            {
                var result = await Run(
                    "<meta name=\"robots\" content=\"noindex\">",
                    configJson: """{"criteria":{"not-hidden":{"expectNoindex":true}}}""");

                Assert.That(Criterion(result, "not-hidden").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // Given a page with no title or description
        [TestFixture]
        public class GivenNothingToMeasure
        {
            // When Search appearance runs, length is left to title-present and description-present
            [Test]
            public async Task LengthCriteriaDoNotFire()
            {
                var result = await Run(string.Empty);

                Assert.That(Criterion(result, "title-length").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                Assert.That(Criterion(result, "description-length").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                Assert.That(Criterion(result, "title-present").Status, Is.Not.EqualTo(ContentCheckStatus.Pass));
                Assert.That(Criterion(result, "description-present").Status, Is.Not.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC10. Given `<link rel="canonical" href="https://example.com/other/">` on `/pricing/`
        [TestFixture]
        public class GivenCanonicalElsewhere
        {
            // When Search appearance runs
            [Test]
            public async Task CanonicalPointsHereWarn()
            {
                var result = await Run("<link rel=\"canonical\" href=\"https://example.com/other/\">", pageUrl: "https://example.com/pricing/");

                Assert.That(Criterion(result, "canonical-points-here").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC11. Given a `title-length` result
        [TestFixture]
        public class GivenLengthWording
        {
            // When its message is read
            [Test]
            public async Task SaysTitleMayBeCutOffSearchResultsDoesnT()
            {
                var result = await Run($"<title>{new string('a', 61)}</title>");

                var criterion = Criterion(result, "title-length");
                Assert.That(criterion.Message, Does.Contain("may be cut off in search results"));
                Assert.That(criterion.Message + criterion.Instruction, Does.Not.Contain("rank").IgnoreCase);
            }

            [Test]
            public async Task LongDescriptionSaysTheSame()
            {
                var result = await Run($"<meta name=\"description\" content=\"{new string('a', 161)}\">");

                var criterion = Criterion(result, "description-length");
                Assert.That(criterion.Message, Does.Contain("may be cut off in search results"));
                Assert.That(criterion.Message + criterion.Instruction, Does.Not.Contain("rank").IgnoreCase);
            }
        }
    }

    public class SadPath
    {
        // AC12. Given a `title-present` failure on a page whose `<title>` comes from the template
        [TestFixture]
        public class GivenFindingsReachEditors
        {
            // When Search appearance runs
            [Test]
            public async Task ResultShownFixerBoth()
            {
                // A head the template renders has no field to match; the findings must still be shown.
                var result = await Run("<title>Chairs</title><meta name=\"description\" content=\"\">");

                var missing = Criterion(result, "description-present");
                Assert.That(missing.Status, Is.EqualTo(ContentCheckStatus.Warn));
                Assert.That(missing.Fixer, Is.EqualTo(ContentCheckFixer.Both));

                var empty = Criterion(await Run("<title></title>"), "title-present");
                Assert.That(empty.Status, Is.EqualTo(ContentCheckStatus.Fail));
                Assert.That(empty.Fixer, Is.EqualTo(ContentCheckFixer.Both));
            }

            [Test]
            public async Task FindingWithAHeadElementIsKept()
            {
                var result = await Run($"<title>{new string('a', 61)}</title>");

                var criterion = Criterion(result, "title-length");
                Assert.That(criterion.Fixer, Is.EqualTo(ContentCheckFixer.Editor));
                Assert.That(criterion.Targets.Single().Element!.Locator, Is.EqualTo("title"));
            }
        }

        // AC13. Given a canonical URL equal to the page's own URL
        [TestFixture]
        public class GivenCanonicalPointingHere
        {
            // When Search appearance runs
            [Test]
            public async Task CanonicalPointsHerePasses()
            {
                var result = await Run("<link rel=\"canonical\" href=\"https://example.com/pricing\">", pageUrl: "https://example.com/pricing/");

                Assert.That(Criterion(result, "canonical-points-here").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        [TestFixture]
        public class GivenContentOutsideTheHead
        {
            [Test]
            public async Task BodyMetaIsIgnored()
            {
                var result = await Run(string.Empty, body: "<meta name=\"robots\" content=\"noindex\"><title>Body title</title>");

                Assert.That(Criterion(result, "not-hidden").Status, Is.EqualTo(ContentCheckStatus.Pass));
                Assert.That(Criterion(result, "title-present").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }
    }

    private static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    private static async Task<ContentCheckResult> Run(
        string head,
        string? configJson = null,
        string? culture = null,
        string? siteName = null,
        string pageUrl = "https://example.com/page/",
        string body = "")
    {
        var html = $"<html><head>{head}</head><body><main>{body}</main></body></html>";
        var document = MarkupTestHelpers.DocumentFor(html);
        var model = ContentCheckPageModel.Build(await document.Value);
        var attribution = ContentCheckPageAttribution.Build(model, ContentCheckAttributionIndex.Empty, culture, null);

        var context = new ContentCheckMarkupContext
        {
            Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
            Culture = culture,
            Markup = new ContentCheckMarkupResult { Success = true, Html = html, Url = pageUrl },
            Document = document,
            PageModel = new Lazy<Task<ContentCheckPageModel>>(() => Task.FromResult(model)),
            Attribution = new Lazy<Task<ContentCheckPageAttribution>>(() => Task.FromResult(attribution)),
        };
        var config = new ContentCheckConfig
        {
            Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
        };

        var collection = new ContentCheckCriterionCollection(() =>
        [
            new TitlePresentCriterion(),
            new TitleNotBoilerplateCriterion(),
            new TitleLengthCriterion(),
            new TitleNotRepetitiveCriterion(),
            new DescriptionPresentCriterion(),
            new DescriptionLengthCriterion(),
            new NotHiddenCriterion(),
            new CanonicalPointsHereCriterion(),
        ]);
        var siteNames = Mock.Of<IContentCheckSiteNameProvider>(p => p.GetSiteNameAsync(It.IsAny<Guid>(), It.IsAny<string?>()) == Task.FromResult(siteName));
        var check = new SearchAppearanceCheck(new FakeInfrastructure(), collection, PhraseLists(), siteNames, NullLogger<SearchAppearanceCheck>.Instance);

        return await check.EvaluateAsync(context, config, CancellationToken.None);
    }

    // The built-in lists, read from the embedded files; no site folder exists.
    private static ContentCheckPhraseLists PhraseLists()
        => new(
            Options.Create(new ContentCheckPhraseListOptions { Path = "no-such-folder" }),
            Mock.Of<IHostEnvironment>(h => h.ContentRootPath == Path.GetTempPath()),
            Mock.Of<ILanguageService>(),
            NullLogger<ContentCheckPhraseLists>.Instance);

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
