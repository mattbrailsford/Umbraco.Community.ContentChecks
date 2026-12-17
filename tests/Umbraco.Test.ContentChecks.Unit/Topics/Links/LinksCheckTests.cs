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
using Umbraco.Community.ContentChecks.Core.Topics.Links;
using Umbraco.Community.ContentChecks.Tests.Unit.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.Links;

// S8: Link text
public class LinksCheckTests
{
    public class HappyPath
    {
        // AC1. Given `<a href="/pricing/">` with no text, no `aria-label`, no `title` and no image
        [TestFixture]
        public class GivenNoText
        {
            // When Link text runs
            [Test]
            public async Task HasTextFail()
            {
                var result = await Run("""<a href="/pricing/"></a>""");

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the link has an aria-label
            [Test]
            public async Task AriaLabelCountsAsText()
            {
                var result = await Run("""<a href="/pricing/" aria-label="Pricing"></a>""");

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC2. Given a link whose only child is `<img alt="Pricing">`
        [TestFixture]
        public class GivenImageWithAltCountsAsText
        {
            // When Link text runs
            [Test]
            public async Task HasTextPasses()
            {
                var result = await Run("""<a href="/pricing/"><img src="/a.jpg" alt="Pricing"></a>""");

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // Given a link whose only content is an image with no alt (or an empty alt) and an Images check in the run
        [TestFixture]
        public class GivenImageOnlyLinkWithImagesInTheRun
        {
            // When Link text runs, the Images check owns it (alt-present, linked-image-alt)
            [TestCase("""<a href="/pricing/"><img src="/a.jpg"></a>""")]
            [TestCase("""<a href="/pricing/"><img src="/a.jpg" alt=""></a>""")]
            public async Task HasTextSkipsIt(string markup)
            {
                var result = await Run(markup, runChecks: [ImagesInRun()]);

                Assert.That(Criterion(result, "has-text").Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // Given the same links but nothing in the run reports them
        [TestFixture]
        public class GivenImageOnlyLinkNobodyElseReports
        {
            // When there is no Images check in the run
            [TestCase("""<a href="/pricing/"><img src="/a.jpg"></a>""")]
            [TestCase("""<a href="/pricing/"><img src="/a.jpg" alt=""></a>""")]
            public async Task LinksOnlyHasTextFails(string markup)
            {
                var result = await Run(markup);

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When the Images check has the matching criterion switched off
            [Test]
            public async Task MissingAltWithAltPresentOffHasTextFails()
            {
                var result = await Run(
                    """<a href="/pricing/"><img src="/a.jpg"></a>""",
                    runChecks: [ImagesInRun("""{"criteria":{"alt-present":{"enabled":false}}}""")]);

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            [Test]
            public async Task EmptyAltWithLinkedImageAltOffHasTextFails()
            {
                var result = await Run(
                    """<a href="/pricing/"><img src="/a.jpg" alt=""></a>""",
                    runChecks: [ImagesInRun("""{"criteria":{"linked-image-alt":{"enabled":false}}}""")]);

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When only the other image criterion is off, the on one still covers its shape
            [Test]
            public async Task EmptyAltWithAltPresentOffButLinkedImageAltOnHasTextSkips()
            {
                var result = await Run(
                    """<a href="/pricing/"><img src="/a.jpg" alt=""></a>""",
                    runChecks: [ImagesInRun("""{"criteria":{"alt-present":{"enabled":false}}}""")]);

                Assert.That(Criterion(result, "has-text").Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // Given a link whose image the Images check will not report
        [TestFixture]
        public class GivenImageOnlyLinkTheImagesCheckSkips
        {
            // When Link text runs, has-text still reports the nameless link
            [TestCase("""<a href="/pricing/"><img src="/a.jpg" alt=""><img src="/b.jpg" alt=""></a>""")]
            [TestCase("""<a href="/pricing/"><div><img src="/a.jpg" alt=""></div></a>""")]
            [TestCase("""<a href="/pricing/"><img src="/a.jpg" role="presentation"></a>""")]
            public async Task HasTextFails(string markup)
            {
                var result = await Run(markup, runChecks: [ImagesInRun()]);

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC3. Given link text "læs mere" on a `da-DK` page
        [TestFixture]
        public class GivenGenericText
        {
            // When Link text runs
            [Test]
            public async Task NotGenericWarn()
            {
                var result = await Run("""<a href="/pricing/">læs mere</a>""", culture: "da-DK");

                Assert.That(Criterion(result, "not-generic").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC4. Given link text "https://umbraco.com/pricing"
        [TestFixture]
        public class GivenBareURL
        {
            // When Link text runs
            [Test]
            public async Task NotGenericWarn()
            {
                var result = await Run("""<a href="/pricing/">https://umbraco.com/pricing</a>""");

                Assert.That(Criterion(result, "not-generic").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC5. Given link text of 16 words and the default maximum of 15
        [TestFixture]
        public class GivenTooLong
        {
            // When Link text runs
            [Test]
            public async Task NotTooLongWarn()
            {
                var result = await Run($"""<a href="/pricing/">{string.Join(' ', Enumerable.Repeat("word", 16))}</a>""");

                Assert.That(Criterion(result, "not-too-long").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // AC6. Given two links with the text "Pricing" and "pricing" going to `/pricing/` and `/plans/`
        [TestFixture]
        public class GivenSameTextDifferentPlaces
        {
            // When Link text runs
            [Test]
            public async Task SameTextSamePlaceWarn()
            {
                var result = await Run("""<a href="/pricing/">Pricing</a><a href="/plans/">pricing</a>""");

                var criterion = Criterion(result, "same-text-same-place");
                Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the same text goes to the same place
            [Test]
            public async Task SamePlacePasses()
            {
                var result = await Run("""<a href="/pricing/">Pricing</a><a href="/pricing/">Pricing</a>""");

                Assert.That(Criterion(result, "same-text-same-place").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC7. Given a link to `/media/x/report.pdf` with text "Annual report"
        [TestFixture]
        public class GivenDocumentTypeNotNamed
        {
            // When Link text runs
            [Test]
            public async Task DocumentTypeNamedWarn()
            {
                var result = await Run("""<a href="/media/x/report.pdf">Annual report</a>""");

                Assert.That(Criterion(result, "document-type-named").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the text names the type
            [Test]
            public async Task NamedTypePasses()
            {
                var result = await Run("""<a href="/media/x/report.pdf?v=2">Annual report (PDF)</a>""");

                Assert.That(Criterion(result, "document-type-named").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC8. Given `<a href="#">Open</a>`
        [TestFixture]
        public class GivenNotCrawlable
        {
            // When Link text runs
            [Test]
            public async Task CrawlableWarn()
            {
                var result = await Run("""<a href="#">Open</a>""");

                Assert.That(Criterion(result, "crawlable").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When an anchor has no href at all
            [Test]
            public async Task AnchorWithoutHrefWarns()
            {
                var result = await Run("""<a>Open</a>""");

                Assert.That(Criterion(result, "crawlable").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When an anchor has no href, the other criteria ignore it
            [Test]
            public async Task AnchorWithoutHrefIsNotJudgedForText()
            {
                var result = await Run("""<a>Open</a>""");

                Assert.That(Criterion(result, "has-text").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }
    }

    public class SadPath
    {
        // AC9. Given `<a href="/x/" aria-label="Read the pricing guide">more</a>`
        [TestFixture]
        public class GivenAriaLabelCountsAsText
        {
            // When Link text runs
            [Test]
            public async Task NotGenericPasses()
            {
                var result = await Run("""<a href="/x/" aria-label="Read the pricing guide">more</a>""");

                Assert.That(Criterion(result, "not-generic").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC10. Given a new Link text check and a `target="_blank"` link with no hint
        [TestFixture]
        public class GivenNewWindowIsOffByDefault
        {
            // When Link text runs
            [Test]
            public async Task ThereIsNoNewWindowAnnouncedResult()
            {
                var result = await Run("""<a href="/x/" target="_blank">Pricing</a>""");

                Assert.That(result.Criteria!.Select(c => c.Alias), Does.Not.Contain("new-window-announced"));
            }
        }

        // AC11. Given "New window announced" switched on and a `target="_blank"` link with no "new window" or "nyt vindue" in its text, `aria-label` or `title`
        [TestFixture]
        public class GivenNewWindowSwitchedOn
        {
            // When Link text runs
            [Test]
            public async Task NewWindowAnnouncedWarn()
            {
                var result = await Run(
                    """<a href="/x/" target="_blank">Pricing</a>""",
                    configJson: """{"criteria":{"new-window-announced":{"enabled":true}}}""");

                Assert.That(Criterion(result, "new-window-announced").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the text says so in Danish
            [Test]
            public async Task HintInTitlePasses()
            {
                var result = await Run(
                    """<a href="/x/" target="_blank" title="Åbner i nyt vindue">Pricing</a>""",
                    configJson: """{"criteria":{"new-window-announced":{"enabled":true}}}""");

                Assert.That(Criterion(result, "new-window-announced").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // A page with no links
        [TestFixture]
        public class GivenNoLinks
        {
            // When Link text runs
            [Test]
            public async Task EveryCriterionNotApplicable()
            {
                var result = await Run("<p>Hello</p>");

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }
    }

    public class Declarations
    {
        // The settings group and descriptions
        [TestFixture]
        public class GivenCriteriaDeclared
        {
            // When the criteria are listed
            [Test]
            public void LinkTextGroupsFourCriteria()
            {
                var grouped = Criteria().Where(c => c.Group == "linkText").Select(c => c.Alias);

                Assert.That(grouped, Is.EquivalentTo(new[] { "has-text", "not-generic", "not-too-long", "same-text-same-place" }));
                Assert.That(Criteria().Select(c => c.Description), Has.None.Empty);
            }
        }
    }

    private static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    private static IReadOnlyList<IContentCheckCriterion> Criteria()
        => new ContentCheckCriterionCollection(() =>
        [
            new HasTextCriterion(),
            new NotGenericCriterion(),
            new NotTooLongCriterion(),
            new SameTextSamePlaceCriterion(),
            new DocumentTypeNamedCriterion(),
            new NewWindowAnnouncedCriterion(),
            new CrawlableCriterion(),
        ]).GetByTopic("links");

    private static IContentCheckCriterion[] ImagesCriteria() => [new AltPresentCriterion(), new LinkedImageAltCriterion()];

    // An Images check in the run, with the given stored config (null: every criterion on its default).
    private static ResolvedContentCheck ImagesInRun(string? configJson = null)
        => new()
        {
            CheckKey = Guid.NewGuid(),
            CheckType = Mock.Of<IContentCheck>(c => c.Alias == "images"),
            Config = new ContentCheckConfig
            {
                Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
            },
        };

    private static async Task<ContentCheckResult> Run(
        string main,
        string? configJson = null,
        string? culture = null,
        ILogger<LinksCheck>? logger = null,
        IReadOnlyList<ResolvedContentCheck>? runChecks = null)
    {
        var html = $"<html><body><main>{main}</main></body></html>";
        var model = ContentCheckPageModel.Build(Parse(html));

        // Each link in the content area comes from its own link picker, so the editor owns it.
        var values = model.Links
            .Where(l => l.InContentArea)
            .Select(l => new ContentCheckFieldValue
            {
                Alias = "link",
                PropertyEditorAlias = "Umbraco.MultiUrlPicker",
                Value = $"[{{\"type\":\"external\",\"url\":\"{l.Node.GetAttributeValue("href", string.Empty)}\"}}]",
            })
            .ToList();
        var attribution = ContentCheckPageAttribution.Build(
            model, ContentCheckAttributionIndex.Build(values, null, _ => null, _ => null), culture, null);

        var context = new ContentCheckMarkupContext
        {
            Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
            Culture = culture,
            Markup = new ContentCheckMarkupResult { Success = true, Html = html },
            Document = MarkupTestHelpers.DocumentFor(html),
            PageModel = new Lazy<Task<ContentCheckPageModel>>(() => Task.FromResult(model)),
            Attribution = new Lazy<Task<ContentCheckPageAttribution>>(() => Task.FromResult(attribution)),
            RunChecks = runChecks ?? [],
        };
        var config = new ContentCheckConfig
        {
            Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
        };

        var check = new LinksCheck(
            new FakeInfrastructure(),
            new ContentCheckCriterionCollection(() => [.. Criteria(), .. ImagesCriteria()]),
            PhraseLists(),
            logger ?? NullLogger<LinksCheck>.Instance);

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
