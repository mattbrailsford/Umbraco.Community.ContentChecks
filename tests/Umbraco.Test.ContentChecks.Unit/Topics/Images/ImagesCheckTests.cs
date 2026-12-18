using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.Images;
using Umbraco.Community.ContentChecks.Tests.Unit.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.Images;

// S6: Images
public class ImagesCheckTests
{
    public class HappyPath
    {
        // AC1. Given an `<img>` with no `alt` and no `role`
        [TestFixture]
        public class GivenAltPresentMissing
        {
            // When Images runs
            [Test]
            public async Task AltPresentFail()
            {
                var result = await Run("""<img src="/media/a.jpg">""");

                var criterion = Criterion(result, "alt-present");
                Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Fail));
                Assert.That(criterion.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "image" }));
                Assert.That(criterion.Fixer, Is.EqualTo(ContentCheckFixer.Both));
            }
        }

        // AC2. Given an `<img alt="">` not inside a link
        [TestFixture]
        public class GivenAltPresentDecorative
        {
            // When Images runs
            [Test]
            public async Task EveryCriterionPasses()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="">""");

                Assert.That(result.Criteria!.Select(c => c.Alias), Is.EquivalentTo(_defaultCriteria));
                Assert.That(result.Criteria!.Select(c => c.Status), Has.All.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC3. Given an `<img role="presentation">` with no `alt`
        [TestFixture]
        public class GivenAltPresentPresentationRole
        {
            // When Images runs
            [Test]
            public async Task AltPresentPasses()
            {
                var result = await Run("""<img src="/media/a.jpg" role="presentation">""");

                Assert.That(Criterion(result, "alt-present").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC4. Given a link whose only child is `<img alt="">`
        [TestFixture]
        public class GivenLinkedImage
        {
            // When Images runs
            [Test]
            public async Task LinkedImageAltFail()
            {
                var result = await Run("""<a href="/pricing"><img src="/media/a.jpg" alt=""></a>""");

                Assert.That(Criterion(result, "linked-image-alt").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the image sits in a <picture> or <span> that is the link's only content
            [TestCase("""<a href="/pricing"><picture><source srcset="/media/a.webp"><img src="/media/a.jpg" alt=""></picture></a>""")]
            [TestCase("""<a href="/pricing"><span><img src="/media/a.jpg" alt=""></span></a>""")]
            [TestCase("""<a href="/pricing"><span><picture><img src="/media/a.jpg" alt=""></picture></span></a>""")]
            public async Task WrappedImageAltFail(string markup)
            {
                var result = await Run(markup);

                Assert.That(Criterion(result, "linked-image-alt").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the wrapper sits beside link text
            [TestCase("""<a href="/pricing"><span><img src="/media/a.jpg" alt=""></span> Pricing</a>""")]
            [TestCase("""<a href="/pricing"><span><img src="/media/a.jpg" alt=""> Pricing</span></a>""")]
            [TestCase("""<span><img src="/media/a.jpg" alt=""></span>""")]
            public async Task WrappedImageWithOtherContentPasses(string markup)
            {
                var result = await Run(markup);

                Assert.That(Criterion(result, "linked-image-alt").Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
            }

            // When the image has no alt attribute at all, alt-present owns it
            [Test]
            public async Task MissingAltIsAltPresentsNotLinkedImageAlts()
            {
                var result = await Run("""<a href="/pricing"><img src="/media/a.jpg"></a>""");

                Assert.That(Criterion(result, "linked-image-alt").Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
                Assert.That(Criterion(result, "alt-present").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the link also has text
            [Test]
            public async Task LinkWithTextIsNotOnlyChildPasses()
            {
                var result = await Run("""<a href="/pricing"><img src="/media/a.jpg" alt=""> Pricing</a>""");

                Assert.That(Criterion(result, "linked-image-alt").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC5. Given alt text "hero-banner.jpg"
        [TestFixture]
        public class GivenFileName
        {
            // When Images runs
            [Test]
            public async Task AltNotFilenameFail()
            {
                var result = await Run("""<img src="/media/hero-banner.jpg" alt="hero-banner.jpg">""");

                Assert.That(Criterion(result, "alt-not-filename").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the alt text ends in an image extension but is not this image's name
            [Test]
            public async Task ExtensionAloneFails()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="Team photo.PNG">""");

                Assert.That(Criterion(result, "alt-not-filename").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC6. Given alt text "billede" on a `da-DK` page
        [TestFixture]
        public class GivenPlaceholderWord
        {
            // When Images runs
            [Test]
            public async Task AltNotPlaceholderWarn()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="billede">""", culture: "da-DK");

                Assert.That(Criterion(result, "alt-not-placeholder").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the same word is on an English page
            [Test]
            public async Task WordFromAnotherLanguagePasses()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="billede">""", culture: "en-US");

                Assert.That(Criterion(result, "alt-not-placeholder").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC7. Given alt text "DSC_1234"
        [TestFixture]
        public class GivenCameraName
        {
            // When Images runs
            [Test]
            public async Task AltNotPlaceholderWarn()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="DSC_1234">""");

                Assert.That(Criterion(result, "alt-not-placeholder").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC8. Given alt text "image of a harbour at dusk"
        [TestFixture]
        public class GivenPrefix
        {
            // When Images runs
            [Test]
            public async Task AltNoPrefixWarn()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="image of a harbour at dusk">""");

                Assert.That(Criterion(result, "alt-no-prefix").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the page is Danish and the alt text starts with "billede af"
            [Test]
            public async Task DanishPrefixWarnOnDanishPage()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="billede af en havn i solnedgang">""", culture: "da-DK");

                Assert.That(Criterion(result, "alt-no-prefix").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the same Danish prefix is on an English page
            [Test]
            public async Task DanishPrefixPassesOnEnglishPage()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="billede af en havn i solnedgang">""", culture: "en-US");

                Assert.That(Criterion(result, "alt-no-prefix").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }

            // When the alt text only starts with the same letters
            [Test]
            public async Task PrefixMustEndAWord()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="image office in the harbour">""");

                Assert.That(Criterion(result, "alt-no-prefix").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC9. Given alt text "Harbour" (7 characters) and the default minimum of 10
        [TestFixture]
        public class GivenTooShort
        {
            // When Images runs
            [Test]
            public async Task AltLengthWarn()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="Harbour">""");

                Assert.That(Criterion(result, "alt-length").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the minimum is lowered to 5 in the settings
            [Test]
            public async Task SettingsChangeTheMinimum()
            {
                var result = await Run(
                    """<img src="/media/a.jpg" alt="Harbour">""",
                    configJson: """{"criteria":{"alt-length":{"enabled":true,"min":5,"max":150}}}""");

                Assert.That(Criterion(result, "alt-length").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC10. Given alt text of 151 characters and the default maximum of 150
        [TestFixture]
        public class GivenTooLong
        {
            // When Images runs
            [Test]
            public async Task AltLengthWarn()
            {
                var result = await Run($"""<img src="/media/a.jpg" alt="{new string('a', 151)}">""");

                Assert.That(Criterion(result, "alt-length").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC11. Given "Not repeated" switched on and two images with different `src` and the alt text "Our team"
        [TestFixture]
        public class GivenRepeated
        {
            // When Images runs
            [Test]
            public async Task AltRepeatedWarnTwoTargets()
            {
                var result = await Run(
                    """<img src="/media/a.jpg" alt="Our team"><img src="/media/b.jpg" alt="Our team">""",
                    configJson: """{"criteria":{"alt-repeated":{"enabled":true}}}""");

                var criterion = Criterion(result, "alt-repeated");
                Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Warn));
                Assert.That(criterion.Targets, Has.Count.EqualTo(2));
            }

            // When both images are the same file, written in different letter case
            [Test]
            public async Task SameSourceInDifferentCaseIsNotRepeated()
            {
                var result = await Run(
                    """<img src="/media/Team.JPG" alt="Our team"><img src="/media/team.jpg" alt="Our team">""",
                    configJson: """{"criteria":{"alt-repeated":{"enabled":true}}}""");

                Assert.That(Criterion(result, "alt-repeated").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }

            // When both images are the same file shown twice
            [Test]
            public async Task SameSourceIsNotRepeated()
            {
                var result = await Run(
                    """<img src="/media/a.jpg?w=100" alt="Our team"><img src="/media/a.jpg?w=200" alt="Our team">""",
                    configJson: """{"criteria":{"alt-repeated":{"enabled":true}}}""");

                Assert.That(Criterion(result, "alt-repeated").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // The settings groups the criteria belong to
        [TestFixture]
        public class GivenCriteriaDeclared
        {
            // When the criteria are listed
            [Test]
            public void AltTextQualityGroupsFiveCriteria()
            {
                var grouped = Criteria().Where(c => c.Group == "altTextQuality").Select(c => c.Alias);

                Assert.That(
                    grouped,
                    Is.EquivalentTo(new[] { "alt-not-filename", "alt-not-placeholder", "alt-no-prefix", "alt-length", "alt-repeated" }));
                Assert.That(Criteria().Single(c => c.Alias == "alt-present").Group, Is.Null);
                Assert.That(Criteria().Single(c => c.Alias == "linked-image-alt").Group, Is.Null);
                Assert.That(Criteria().Select(c => c.Description), Has.None.Empty);
            }
        }
    }

    public class SadPath
    {
        // AC12. Given a new Images check and two images sharing alt text
        [TestFixture]
        public class GivenRepeatedIsOffByDefault
        {
            // When Images runs
            [Test]
            public async Task ThereNoAltRepeatedResult()
            {
                var result = await Run("""<img src="/media/a.jpg" alt="Our team"><img src="/media/b.jpg" alt="Our team">""");

                Assert.That(result.Criteria!.Select(c => c.Alias), Does.Not.Contain("alt-repeated"));
            }
        }

        // An image in the template, not the editor's content
        [TestFixture]
        public class GivenImageInTemplate
        {
            // When Images runs
            [Test]
            public async Task FindingIsLeftOutAndLogged()
            {
                var logger = new CapturingLogger();

                var result = await Run(
                    """<img src="/media/a.jpg" alt="Harbour at dusk">""",
                    header: """<img src="/logo.svg">""",
                    logger: logger);

                Assert.That(result.Criteria!.Select(c => c.Alias), Does.Not.Contain("alt-present"));
                Assert.That(logger.Entries, Has.Count.EqualTo(1));
                Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Information));
                Assert.That(logger.Entries[0].Message, Does.Contain("alt-present"));
            }
        }

        // The page could not be fetched
        [TestFixture]
        public class GivenTheFetchFailedWithAStatusCode
        {
            // When Images runs
            [Test]
            public async Task NotEvaluatedAndSaysWhy()
            {
                var result = await Run("<p>Hello</p>", markup: new ContentCheckMarkupResult { Success = false, StatusCode = 404 });

                Assert.Multiple(() =>
                {
                    Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotEvaluated));
                    Assert.That(result.NotEvaluatedReason, Is.EqualTo(ContentCheckNotEvaluatedReason.Error));
                    Assert.That(result.Message, Is.EqualTo("The page responded with status 404."));
                });
            }
        }

        // A page with no images
        [TestFixture]
        public class GivenNoImages
        {
            // When Images runs
            [Test]
            public async Task EveryCriterionNotApplicable()
            {
                var result = await Run("<p>Hello</p>");

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }
    }

    private static readonly string[] _defaultCriteria =
    [
        "alt-present", "linked-image-alt", "alt-not-filename", "alt-not-placeholder", "alt-no-prefix", "alt-length",
    ];

    private static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    private static IReadOnlyList<IContentCheckCriterion> Criteria()
        => new ContentCheckCriterionCollection(() =>
        [
            new AltPresentCriterion(),
            new LinkedImageAltCriterion(),
            new AltNotFilenameCriterion(),
            new AltNotPlaceholderCriterion(),
            new AltNoPrefixCriterion(),
            new AltLengthCriterion(),
            new AltRepeatedCriterion(),
        ]).GetByTopic("images");

    private static async Task<ContentCheckResult> Run(
        string main,
        string? configJson = null,
        string? culture = null,
        string header = "",
        ILogger<ImagesCheck>? logger = null,
        ContentCheckMarkupResult? markup = null)
    {
        var html = $"<html><body><header>{header}</header><main>{main}</main></body></html>";
        var model = ContentCheckPageModel.Build(Parse(html));

        // Each image in the content area comes from its own media picker, so the editor owns it.
        var media = model.Images
            .Where(i => i.InContentArea)
            .ToDictionary(_ => Guid.NewGuid(), i => ContentCheckAttributionIndex.NormalizeImage(i.Node.GetAttributeValue("src", string.Empty)));
        var values = media
            .Select(m => new ContentCheckFieldValue
            {
                Alias = "image",
                PropertyEditorAlias = "Umbraco.MediaPicker3",
                Value = $"[{{\"mediaKey\":\"{m.Key}\"}}]",
            })
            .ToList();
        var attribution = ContentCheckPageAttribution.Build(
            model, ContentCheckAttributionIndex.Build(values, null, key => media.GetValueOrDefault(key), _ => null), culture, null);

        var context = new ContentCheckMarkupContext
        {
            Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
            Culture = culture,
            Markup = markup ?? new ContentCheckMarkupResult { Success = true, Html = html },
            Document = MarkupTestHelpers.DocumentFor(html),
            PageModel = new Lazy<Task<ContentCheckPageModel>>(() => Task.FromResult(model)),
            Attribution = new Lazy<Task<ContentCheckPageAttribution>>(() => Task.FromResult(attribution)),
        };
        var config = new ContentCheckConfig
        {
            Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
        };

        var check = new ImagesCheck(
            new FakeInfrastructure(),
            new ContentCheckCriterionCollection(() => Criteria()),
            PhraseLists(),
            logger ?? NullLogger<ImagesCheck>.Instance);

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

    private sealed class CapturingLogger : ILogger<ImagesCheck>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
