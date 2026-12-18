using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Topics;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Markup;

// S4: Markup problems are sorted between editor and template
public class ContentCheckPageModelAttributionTests
{
    private static ContentCheckPageModel Build(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return ContentCheckPageModel.Build(document);
    }

    private static readonly Guid _heroMedia = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _pricingPage = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid _featuresPage = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static string? MediaUrl(Guid key) => key == _heroMedia ? "/media/hero.jpg" : null;

    private static string? DocumentUrl(Guid key)
        => key == _pricingPage ? "/pricing/" : key == _featuresPage ? "/features/" : null;

    private static ContentCheckFieldValue Field(string alias, string editor, object? value, params ContentCheckLocationStep[] path)
        => new() { Alias = alias, PropertyEditorAlias = editor, Value = value, Path = path };

    private static ContentCheckFieldValue MediaPicker(string alias, Guid media, params ContentCheckLocationStep[] path)
        => Field(alias, "Umbraco.MediaPicker3", $"[{{\"mediaKey\":\"{media}\"}}]", path);

    private static ContentCheckFieldValue RichText(string alias, string markup)
        => Field(alias, "Umbraco.RichText", markup);

    private static ContentCheckFieldValue ExternalLinks(string alias, params string[] urls)
        => Field(alias, "Umbraco.MultiUrlPicker", "[" + string.Join(",", urls.Select(u => $"{{\"type\":\"external\",\"url\":\"{u}\"}}")) + "]");

    private static (ContentCheckPageModel Model, ContentCheckPageAttribution Attribution) Attribute(
        string html,
        string? nodeName = null,
        params ContentCheckFieldValue[] values)
    {
        var model = Build(html);
        var index = ContentCheckAttributionIndex.Build(values, nodeName, MediaUrl, DocumentUrl);
        return (model, ContentCheckPageAttribution.Build(model, index, "en-US", null));
    }

    private static bool AnyInContentArea(ContentCheckPageModel model)
        => model.Links.Concat(model.Headings).Concat(model.Images).Any(e => e.InContentArea);

    public class EmptyKeys
    {
        // Given an empty heading in the content area, which can never match a field
        [TestFixture]
        public class GivenEmptyHeading
        {
            // When the page is attributed
            [Test]
            public void StaysWithTheEditor()
            {
                var (model, attribution) = Attribute("<main><h2>&nbsp;</h2></main>");

                Assert.That(attribution.Get(model.Headings.Single()).Origin, Is.EqualTo(ContentCheckAttributionOrigin.Field));
            }
        }

        // Given an image with no src in the content area
        [TestFixture]
        public class GivenImageWithoutSrc
        {
            // When the page is attributed
            [Test]
            public void KeepsTheOtherPageRule()
            {
                var (model, attribution) = Attribute("<main><img alt=\"x\"></main>");

                Assert.That(attribution.Get(model.Images.Single()).Origin, Is.EqualTo(ContentCheckAttributionOrigin.OtherPage));
            }
        }
    }

    public class HappyPath
    {
        // AC1. Given a page with a `<main>` element
        [TestFixture]
        public class GivenContentAreaFromMain
        {
            // When the page model is built
            [Test]
            public void ContentAreaMain()
            {
                var model = Build("<div role=\"main\"></div><main id=\"m\"></main><main></main>");

                Assert.That(model.ContentArea?.Id, Is.EqualTo("m"));
            }
        }

        // AC2. Given a page with no `<main>` and one `[role="main"]` element
        [TestFixture]
        public class GivenContentAreaFromRole
        {
            // When the page model is built
            [Test]
            public void ContentAreaElement()
            {
                var model = Build("<div id=\"other\"></div><div id=\"r\" role=\"main\"></div>");

                Assert.That(model.ContentArea?.Id, Is.EqualTo("r"));
            }
        }

        // AC3. Given a `<nav>` inside `<main>`
        [TestFixture]
        public class GivenExclusionsInsideMain
        {
            // When the page model is built
            [Test]
            public void LinksNavOutsideContentArea()
            {
                var model = Build("<main><a href=\"/in\">in</a><nav><a href=\"/nav\">nav</a></nav></main>");

                Assert.That(
                    model.Links.Where(l => !l.InContentArea).Select(l => l.Node.GetAttributeValue("href", string.Empty)),
                    Is.EqualTo(new[] { "/nav" }));
            }
        }

        // AC4. Given an image picked in block `contentRows > heroBanner` and rendered inside `<main>` with `?width=800` on its `src`
        [TestFixture]
        public class GivenImageInAField
        {
            // When the page model is built
            [Test]
            public void ImageTargetHasPropertyAliasImageBlockPathElementLocator()
            {
                var step = new ContentCheckLocationStep { PropertyAlias = "contentRows", ElementKey = Guid.NewGuid(), Index = 1 };
                var hero = new ContentCheckLocationStep { PropertyAlias = "heroBanner", ElementKey = Guid.NewGuid(), Index = 1 };
                var (model, attribution) = Attribute(
                    "<header><nav><a href=\"/\">Home</a></nav></header><main><img src=\"/media/hero.jpg?width=800\" alt=\"\"></main>",
                    null,
                    MediaPicker("image", _heroMedia, step, hero));

                var attributed = attribution.Get(model.Images[0]);

                Assert.Multiple(() =>
                {
                    Assert.That(attributed.Origin, Is.EqualTo(ContentCheckAttributionOrigin.Field));
                    Assert.That(attributed.Targets, Has.Count.EqualTo(1));
                    Assert.That(attributed.Targets[0].PropertyAlias, Is.EqualTo("image"));
                    Assert.That(attributed.Targets[0].Path, Is.EqualTo(new[] { step, hero }));
                    Assert.That(attributed.Targets[0].Element?.Locator, Is.EqualTo("img[src=\"/media/hero.jpg?width=800\"]"));
                });
            }
        }

        // AC5. Given a Rich Text field with a `{localLink:…}` link to the Pricing page, rendered as `/pricing/`
        [TestFixture]
        public class GivenRichTextLocalLink
        {
            // When the page model is built
            [Test]
            public void LinkAttributedRichTextField()
            {
                var body = RichText("body", $"<p><a href=\"/{{localLink:umb://document/{_pricingPage}}}\" type=\"document\">Pricing</a></p>");
                var (model, attribution) = Attribute("<main><p><a href=\"/pricing/\">Pricing</a></p></main>", null, body);

                var attributed = attribution.Get(model.Links[0]);

                Assert.That(attributed.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "body" }));
            }
        }

        // AC6. Given a Rich Text heading `Fish &amp; Chips&nbsp; with <em>style</em>`
        [TestFixture]
        public class GivenHeadingText
        {
            // When the page model is built
            [Test]
            public void RenderedHeadingFishChipsStyleAttributedField()
            {
                var body = RichText("body", "<h2>Fish &amp; Chips&nbsp; with <em>style</em></h2>");
                var (model, attribution) = Attribute("<main><h2>Fish &amp; Chips&nbsp; with <em>style</em></h2></main>", null, body);

                Assert.That(attribution.Get(model.Headings[0]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "body" }));
            }
        }

        // AC7. Given a Text String value `Q&A &amp; more` used as a heading
        [TestFixture]
        public class GivenTextStringHeadingNotDecoded
        {
            // When the page model is built
            [Test]
            public void RenderedHeadingAttributedTextString()
            {
                var title = Field("title", "Umbraco.TextBox", "Q&A &amp; more");
                var (model, attribution) = Attribute("<main><h1>Q&amp;A &amp;amp; more</h1></main>", null, title);

                Assert.That(attribution.Get(model.Headings[0]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "title" }));
            }
        }

        // AC8. Given the same image in a Rich Text field and an image block
        [TestFixture]
        public class GivenSeveralMatchingFields
        {
            // When the page model is built
            [Test]
            public void ImageHasOneTargetPerField()
            {
                var body = RichText("body", $"<p><img data-udi=\"umb://media/{_heroMedia:N}\" src=\"/media/hero.jpg?width=400\"></p>");
                var block = MediaPicker("image", _heroMedia);
                var (model, attribution) = Attribute("<main><img src=\"/media/hero.jpg?width=400\"></main>", null, body, block);

                Assert.That(attribution.Get(model.Images[0]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "body", "image" }));
            }

            // When the page model is built
            [Test]
            public void TwoIdenticalImagesFromTheirOwnFieldsTakeOneEach()
            {
                var (model, attribution) = Attribute(
                    "<main><img src=\"/media/hero.jpg\"><img src=\"/media/hero.jpg\"></main>",
                    null,
                    MediaPicker("first", _heroMedia),
                    MediaPicker("second", _heroMedia));

                Assert.Multiple(() =>
                {
                    Assert.That(attribution.Get(model.Images[0]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "first" }));
                    Assert.That(attribution.Get(model.Images[1]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "second" }));
                });
            }
        }

        // AC9. Given footer social links that are fields on Home and appear nowhere in `<main>`
        [TestFixture]
        public class GivenOutsideMainMatchedLeftover
        {
            // When Home's page model is built
            [Test]
            public void ThoseLinksAttributedHomeFieldsEditor()
            {
                var (model, attribution) = Attribute(
                    "<main><a href=\"/pricing/\">p</a></main><footer><a href=\"https://x.com/acme\">X</a><a href=\"https://linkedin.com/acme\">in</a></footer>",
                    null,
                    ExternalLinks("socialLinks", "https://x.com/acme", "https://linkedin.com/acme"));

                var footerLinks = model.Links.Where(l => !l.InContentArea).Select(attribution.Get).ToList();

                Assert.Multiple(() =>
                {
                    Assert.That(footerLinks, Has.Count.EqualTo(2));
                    Assert.That(footerLinks.Select(a => a.Origin), Is.All.EqualTo(ContentCheckAttributionOrigin.Field));
                    Assert.That(footerLinks.Select(a => a.Fixer), Is.All.EqualTo(ContentCheckFixer.Editor));
                    Assert.That(footerLinks.SelectMany(a => a.Targets).Select(t => t.PropertyAlias), Is.All.EqualTo("socialLinks"));
                });
            }
        }
    }

    public class Locators
    {
        // Given an image whose src has an encoded ampersand
        [TestFixture]
        public class GivenEncodedSrc
        {
            // When the page model is built
            [Test]
            public void LocatorUsesDecodedValue()
            {
                var model = Build("<main><img src=\"/a.jpg?w=1&amp;h=2\"></main>");

                Assert.That(model.Images[0].Locator, Is.EqualTo("img[src=\"/a.jpg?w=1&h=2\"]"));
            }
        }
    }

    public class ContentAreaEdges
    {
        // Given a page with neither `<main>` nor `[role="main"]`
        [TestFixture]
        public class GivenNoContentArea
        {
            // When the page model is built
            [Test]
            public void ContentAreaIsNull() => Assert.That(Build("<div><a href=\"/x\">x</a></div>").ContentArea, Is.Null);

            // When the page model is built
            [Test]
            public void NoElementInContentArea() => Assert.That(AnyInContentArea(Build("<div><a href=\"/x\">x</a><h1>t</h1><img src=\"/i.jpg\"></div>")), Is.False);
        }

        // Given a `<header>` inside `<main>`
        [TestFixture]
        public class GivenHeaderInsideMain
        {
            // When the page model is built
            [Test]
            public void HeaderLinkOutsideContentArea() => Assert.That(Build("<main><header><a href=\"/h\">h</a></header></main>").Links[0].InContentArea, Is.False);
        }

        // Given a `<footer>` inside `<main>`
        [TestFixture]
        public class GivenFooterInsideMain
        {
            // When the page model is built
            [Test]
            public void FooterLinkOutsideContentArea() => Assert.That(Build("<main><footer><a href=\"/f\">f</a></footer></main>").Links[0].InContentArea, Is.False);
        }

        // Given a nested `[data-contentchecks-ignore]` inside `<main>`
        [TestFixture]
        public class GivenIgnoreInsideMain
        {
            // When the page model is built
            [Test]
            public void IgnoredLinkOutsideContentArea() => Assert.That(Build("<main><div data-contentchecks-ignore><p><a href=\"/i\">i</a></p></div></main>").Links[0].InContentArea, Is.False);
        }
    }

    public class SadPath
    {
        // AC10. Given a nav link to `/features/` and a Rich Text link to `/features/` in `<main>`
        [TestFixture]
        public class GivenNavLinkSharingAContentURL
        {
            // When the page model is built
            [Test]
            public void NavLinkTemplate()
            {
                var body = RichText("body", $"<p><a href=\"/{{localLink:umb://document/{_featuresPage}}}\">Features</a></p>");
                var (model, attribution) = Attribute(
                    "<header><nav><a href=\"/features/\">Features</a></nav></header><main><p><a href=\"/features/\">Features</a></p></main>",
                    null,
                    body);

                var nav = attribution.Get(model.Links.Single(l => !l.InContentArea));
                var content = attribution.Get(model.Links.Single(l => l.InContentArea));

                Assert.Multiple(() =>
                {
                    Assert.That(nav.Origin, Is.EqualTo(ContentCheckAttributionOrigin.Template));
                    Assert.That(nav.Fixer, Is.EqualTo(ContentCheckFixer.Template));
                    Assert.That(content.Origin, Is.EqualTo(ContentCheckAttributionOrigin.Field));
                });
            }
        }

        // An anchor with no href has no address to match a field with
        [TestFixture]
        public class GivenAnchorWithoutHrefInTheContentArea
        {
            // When the page model is built
            [Test]
            public void AttributedToTheEditor()
            {
                var (model, attribution) = Attribute("<main><p><a>Open</a></p></main>");

                Assert.That(attribution.Get(model.AnchorsWithoutHref.Single()).Origin, Is.EqualTo(ContentCheckAttributionOrigin.Field));
            }
        }

        // AC11. Given an article card in `<main>` whose image alt text is missing and matches no field
        [TestFixture]
        public class GivenUnmatchedInTheContentArea
        {
            // When the Images topic runs
            [Test]
            public void ResultWarnNotFailOnlyElementTargetMessageEndingThis()
            {
                var (model, attribution) = Attribute("<main><article><img src=\"/media/other-page.jpg\"></article></main>");

                var attributed = attribution.Get(model.Images[0]);

                Assert.Multiple(() =>
                {
                    Assert.That(attributed.Origin, Is.EqualTo(ContentCheckAttributionOrigin.OtherPage));
                    Assert.That(attributed.Targets, Has.Count.EqualTo(1));
                    Assert.That(attributed.Targets[0].PropertyAlias, Is.Null);
                    Assert.That(attributed.Targets[0].Element?.Locator, Is.EqualTo("img[src=\"/media/other-page.jpg\"]"));
                    Assert.That(attributed.CapStatus(ContentCheckStatus.Fail), Is.EqualTo(ContentCheckStatus.Warn));
                    Assert.That(attributed.CapStatus(ContentCheckStatus.Pass), Is.EqualTo(ContentCheckStatus.Pass));
                    Assert.That(attributed.AppendNote("Alt text is missing."), Does.EndWith("This comes from another page."));
                });
            }
        }

        // AC11 (through a markup topic). Given a criterion that fails an unmatched content-area image
        [TestFixture]
        public class GivenUnmatchedImageThroughATopic
        {
            // When the topic runs
            [Test]
            public async Task WarnResultWithOnlyAnElementTargetAndTheOtherPageNote()
            {
                var result = await RunTopic("<main><img src=\"/media/other-page.jpg\"></main>", []);

                var criterion = result.Criteria!.Single();
                Assert.Multiple(() =>
                {
                    Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Warn));
                    Assert.That(criterion.Targets, Has.Count.EqualTo(1));
                    Assert.That(criterion.Targets[0].PropertyAlias, Is.Null);
                    Assert.That(criterion.Targets[0].Element, Is.Not.Null);
                    Assert.That(criterion.Message, Does.EndWith("This comes from another page."));
                    Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Warn));
                });
            }

            // When the page also has an image from the page's own field
            [Test]
            public async Task FieldImageKeepsFailAndOtherPageImageGetsItsOwnWarn()
            {
                var result = await RunTopic(
                    "<main><img src=\"/media/hero.jpg\"><img src=\"/media/other-page.jpg\"></main>",
                    [MediaPicker("image", _heroMedia)]);

                var field = result.Criteria!.Single(c => c.Targets.Any(t => t.PropertyAlias is not null));
                var other = result.Criteria!.Single(c => c.Targets.All(t => t.PropertyAlias is null));
                Assert.Multiple(() =>
                {
                    Assert.That(result.Criteria, Has.Count.EqualTo(2));
                    Assert.That(field.Status, Is.EqualTo(ContentCheckStatus.Fail));
                    Assert.That(field.Message, Is.EqualTo("Image has no alt text."));
                    Assert.That(field.Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "image" }));
                    Assert.That(other.Status, Is.EqualTo(ContentCheckStatus.Warn));
                    Assert.That(other.Message, Does.EndWith("This comes from another page."));
                    Assert.That(other.Targets, Has.Count.EqualTo(1));
                    Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Fail));
                });
            }
        }

        // AC12. Given a page with neither `<main>` nor `[role="main"]`
        [TestFixture]
        public class GivenNoContentAreaUnmatchedDropped
        {
            // When an image matching no field has no alt text
            [Test]
            public void FindingTemplateNotShown()
            {
                var (model, attribution) = Attribute("<div><img src=\"/media/theme.png\"></div>");

                var attributed = attribution.Get(model.Images[0]);

                Assert.Multiple(() =>
                {
                    Assert.That(attribution.HasContentArea, Is.False);
                    Assert.That(attributed.Origin, Is.EqualTo(ContentCheckAttributionOrigin.Template));
                    Assert.That(attributed.Fixer, Is.EqualTo(ContentCheckFixer.Template));
                });
            }

            // When the finding is run through a markup topic
            [Test]
            public async Task FindingAbsentFromTheTopicsCriteria()
            {
                var result = await RunTopic("<div><img src=\"/media/theme.png\"></div>", []);

                Assert.That(result.Criteria, Is.Empty);
            }

            // When an image matching a field has no alt text
            [Test]
            public void MatchingElementStillEditor()
            {
                var (model, attribution) = Attribute("<div><img src=\"/media/hero.jpg\"></div>", null, MediaPicker("image", _heroMedia));

                Assert.That(attribution.Get(model.Images[0]).Origin, Is.EqualTo(ContentCheckAttributionOrigin.Field));
            }
        }

        // AC13. Given a page with neither `<main>` nor `[role="main"]`
        [TestFixture]
        public class GivenNoContentAreaLogged
        {
            // When the markup topics run
            [Test]
            public async Task OneInformationLogEntryItemRunSaysNoContentArea()
            {
                var logger = new CapturingLogger();
                var builder = CreateBuilder(logger);
                var content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page");

                await builder.BuildAsync(content, "en-US", null, Build("<div><img src=\"/a.jpg\"></div>"), null, CancellationToken.None);

                Assert.Multiple(() =>
                {
                    Assert.That(logger.Entries, Has.Count.EqualTo(1));
                    Assert.That(logger.Entries[0].Level, Is.EqualTo(LogLevel.Information));
                    Assert.That(logger.Entries[0].Message, Does.Contain("No content area"));
                    Assert.That(logger.Entries[0].Message, Does.Contain(content.Key.ToString()));
                    Assert.That(logger.Entries[0].Message, Does.Contain("en-US"));
                });
            }

            // When the markup topics run on a page with a content area
            [Test]
            public async Task NothingLoggedWhenThereIsAContentArea()
            {
                var logger = new CapturingLogger();
                var builder = CreateBuilder(logger);

                await builder.BuildAsync(new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"), null, null, Build("<main><img src=\"/a.jpg\"></main>"), null, CancellationToken.None);

                Assert.That(logger.Entries, Is.Empty);
            }

            // When the builder reads the item's own fields and name
            [Test]
            public async Task BuilderMatchesAgainstTheItemsFieldsAndName()
            {
                var builder = CreateBuilder(new CapturingLogger());
                var content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                    .SetValue("hero", $"[{{\"mediaKey\":\"{_heroMedia}\"}}]")
                    .SetPropertyEditorAlias("hero", "Umbraco.MediaPicker3");
                var model = Build("<main><img src=\"/media/hero.jpg?w=1\"></main>");

                var attribution = await builder.BuildAsync(content, null, null, model, null, CancellationToken.None);

                Assert.That(attribution.Get(model.Images[0]).Targets.Select(t => t.PropertyAlias), Is.EqualTo(new[] { "hero" }));
            }

            private static ContentCheckAttributionBuilder CreateBuilder(ILogger<ContentCheckAttributionBuilder> logger)
            {
                var languages = new Mock<ILanguageService>();
                languages.Setup(l => l.GetDefaultIsoCodeAsync()).ReturnsAsync("en-US");

                // Like the real provider, resolving a URL outside a request needs an Umbraco context.
                var contextEntered = false;
                var contextFactory = new Mock<IUmbracoContextFactory>();
                contextFactory.Setup(f => f.EnsureUmbracoContext()).Callback(() => contextEntered = true).Returns((UmbracoContextReference)null!);
                var urls = new Mock<IPublishedUrlProvider>();
                urls.Setup(u => u.GetMediaUrl(_heroMedia, It.IsAny<UrlMode>(), It.IsAny<string?>(), It.IsAny<string>(), It.IsAny<Uri?>()))
                    .Returns(() => contextEntered ? "/media/hero.jpg" : throw new InvalidOperationException("No Umbraco context."));
                return new ContentCheckAttributionBuilder(
                    new ContentCheckFieldReader(new ContentCheckElementSourceCollection(() => []), Mock.Of<IContentTypeService>(), languages.Object),
                    urls.Object,
                    contextFactory.Object,
                    Mock.Of<IDomainService>(d => d.GetAssignedDomainsAsync(It.IsAny<Guid>(), It.IsAny<bool>()) == Task.FromResult(Enumerable.Empty<IDomain>())),
                    Mock.Of<Umbraco.Cms.Core.Services.Navigation.IDocumentNavigationQueryService>(),
                    logger);
            }
        }
    }

    private static async Task<ContentCheckResult> RunTopic(string html, ContentCheckFieldValue[] values)
    {
        var model = Build(html);
        var attribution = ContentCheckPageAttribution.Build(
            model, ContentCheckAttributionIndex.Build(values, null, MediaUrl, DocumentUrl), null, null);
        var criterion = new FailEveryImageCriterion(model);
        var topic = new FakeMarkupTopic(new ContentCheckCriterionCollection(() => [criterion]));
        var context = new ContentCheckMarkupContext
        {
            Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
            Markup = new ContentCheckMarkupResult { Success = true, Html = html },
            Document = MarkupTestHelpers.DocumentFor(html),
            PageModel = new Lazy<Task<ContentCheckPageModel>>(() => Task.FromResult(model)),
            Attribution = new Lazy<Task<ContentCheckPageAttribution>>(() => Task.FromResult(attribution)),
        };

        return await topic.EvaluateAsync(context, new ContentCheckConfig(), CancellationToken.None);
    }

    [ContentCheck("fake-markup-topic", "Fake markup topic")]
    private sealed class FakeMarkupTopic(ContentCheckCriterionCollection criteria)
        : MarkupTopicContentCheckBase<string, object>(
            new FakeInfrastructure(), criteria, Mock.Of<IContentCheckPhraseLists>(), new SilentLogger())
    {
        public override string Description => "Fake";

        protected override Task<IReadOnlyList<string>> CollectItemsAsync(
            ContentCheckMarkupContext context, object config, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<string>>(["x"]);
    }

    // Fails once for the page, with one element-only target per image, as a real criterion would.
    private sealed class FailEveryImageCriterion(ContentCheckPageModel model) : IContentCheckCriterion
    {
        public string Alias => "alt-present";

        public string Name => "Alt present";

        public string Description => "Stub";

        public string TopicAlias => "fake-markup-topic";

        public string? Group => null;

        public ContentCheckFixer Fixer => ContentCheckFixer.Editor;

        public ContentCheckStatus DefaultStatus => ContentCheckStatus.Fail;

        public bool DefaultOn => true;

        public Type ConfigType => typeof(object);

        public Type ItemType => typeof(string);

        public IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<object> items, object config, ContentCheckCriterionContext context)
            =>
            [
                new ContentCheckCriterionResult
                {
                    Alias = Alias,
                    Name = Name,
                    Status = ContentCheckStatus.Fail,
                    Message = "Image has no alt text.",
                    Targets = model.Images.Select(i => new ContentCheckTarget { Element = i.ToTargetElement() }).ToList(),
                },
            ];
    }

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }

    private sealed class SilentLogger : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
        }
    }

    private sealed class CapturingLogger : ILogger<ContentCheckAttributionBuilder>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }
}
