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
using Umbraco.Community.ContentChecks.Core.Topics.Headings;
using Umbraco.Community.ContentChecks.Tests.Unit.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.Headings;

// S7: Headings
public class HeadingsCheckTests
{
    public class HappyPath
    {
        // AC1. Given a page with no `<h1>`
        [TestFixture]
        public class GivenNoH1
        {
            // When Headings runs
            [Test]
            public async Task HasH1Fail()
            {
                var result = await Run("<h2>Intro</h2>");

                Assert.That(Criterion(result, "has-h1").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            [Test]
            public async Task SingleH1Passes()
            {
                var result = await Run("<h2>Intro</h2>");

                Assert.That(Criterion(result, "single-h1").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC2. Given a page with two `<h1>` elements
        [TestFixture]
        public class GivenSeveralH1s
        {
            // When Headings runs
            [Test]
            public async Task SingleH1Warn()
            {
                var result = await Run("<h1>One</h1><h1>Two</h1>");

                var criterion = Criterion(result, "single-h1");
                Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Warn));
                Assert.That(criterion.Targets, Has.Count.EqualTo(2));
            }

            [Test]
            public async Task HasH1Passes()
            {
                var result = await Run("<h1>One</h1><h1>Two</h1>");

                Assert.That(Criterion(result, "has-h1").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC3. Given a stored config from before the split, with a `one-h1` block
        [TestFixture]
        public class GivenOldOneH1Config
        {
            // When Headings runs
            [Test]
            public async Task BlockIsIgnoredAndCriteriaUseDefaults()
            {
                var result = await Run("<h1>One</h1><h1>Two</h1>", """{"criteria":{"one-h1":{"enabled":false,"allowSeveral":true}}}""");

                Assert.That(result.Criteria!.Select(c => c.Alias), Does.Not.Contain("one-h1"));
                Assert.That(Criterion(result, "single-h1").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC4. Given an `<h2>` followed by an `<h4>` in the content area
        [TestFixture]
        public class GivenSkippedLevel
        {
            // When Headings runs
            [Test]
            public async Task NoSkippedLevelsWarn()
            {
                var result = await Run("<h1>Title</h1><h2>A</h2><h4>B</h4>");

                var criterion = Criterion(result, "no-skipped-levels");
                Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Warn));
                Assert.That(criterion.Targets, Has.Count.EqualTo(1));
            }
        }

        // AC5. Given an `<h3>` holding only `&nbsp;`
        [TestFixture]
        public class GivenEmptyHeading
        {
            // When Headings runs
            [Test]
            public async Task NotEmptyFail()
            {
                var result = await Run("<h1>Title</h1><h2>Intro</h2><h3>&nbsp;</h3>");

                Assert.That(Criterion(result, "not-empty").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC6. Given a `<p>` whose only content is `<strong>Opening hours</strong>`
        [TestFixture]
        public class GivenFakeHeading
        {
            // When Headings runs
            [Test]
            public async Task NoFakeHeadingsWarn()
            {
                var result = await Run("<h1>Title</h1><p><strong>Opening hours</strong></p>");

                Assert.That(Criterion(result, "no-fake-headings").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC7. Given a heading of 121 characters and the default maximum of 120
        [TestFixture]
        public class GivenLongHeading
        {
            // When Headings runs
            [Test]
            public async Task HeadingLengthWarn()
            {
                var result = await Run($"<h1>{new string('a', 121)}</h1>");

                Assert.That(Criterion(result, "heading-length").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }
    }

    public class SadPath
    {
        // AC8. Given a `<p>` holding only `<strong>` text of 81 characters and the default maximum of 80
        [TestFixture]
        public class GivenLongBoldParagraphIsNotAHeading
        {
            // When Headings runs
            [Test]
            public async Task NoFakeHeadingsPasses()
            {
                var result = await Run($"<h1>Title</h1><p><strong>{new string('a', 81)}</strong></p>");

                Assert.That(Criterion(result, "no-fake-headings").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC9. Given an `<h2>` then an `<h4>` in the footer only
        [TestFixture]
        public class GivenSkippedLevelOutsideTheContentArea
        {
            // When Headings runs
            [Test]
            public async Task NoSkippedLevelsPasses()
            {
                var result = await Run("<h1>Title</h1>", footer: "<h2>A</h2><h4>B</h4>");

                Assert.That(Criterion(result, "no-skipped-levels").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }
    }

    private static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    private static async Task<ContentCheckResult> Run(string main, string? configJson = null, string footer = "")
    {
        var html = $"<html><body><main>{main}</main><footer>{footer}</footer></body></html>";
        var model = ContentCheckPageModel.Build(Parse(html));
        var attribution = ContentCheckPageAttribution.Build(model, ContentCheckAttributionIndex.Empty, null, null);

        var context = new ContentCheckMarkupContext
        {
            Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
            Markup = new ContentCheckMarkupResult { Success = true, Html = html },
            Document = MarkupTestHelpers.DocumentFor(html),
            PageModel = new Lazy<Task<ContentCheckPageModel>>(() => Task.FromResult(model)),
            Attribution = new Lazy<Task<ContentCheckPageAttribution>>(() => Task.FromResult(attribution)),
        };
        var config = new ContentCheckConfig
        {
            Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
        };

        var collection = new ContentCheckCriterionCollection(() =>
        [
            new HasH1Criterion(),
            new SingleH1Criterion(),
            new NoSkippedLevelsCriterion(),
            new NotEmptyCriterion(),
            new NoFakeHeadingsCriterion(),
            new HeadingLengthCriterion(),
        ]);
        var check = new HeadingsCheck(new FakeInfrastructure(), collection, PhraseLists(), NullLogger<HeadingsCheck>.Instance);

        return await check.EvaluateAsync(context, config, CancellationToken.None);
    }

    private static HtmlAgilityPack.HtmlDocument Parse(string html)
    {
        var document = new HtmlAgilityPack.HtmlDocument();
        document.LoadHtml(html);
        return document;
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
