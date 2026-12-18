using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.Images;
using Umbraco.Community.ContentChecks.Core.Topics.Links;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

// S8: Links. has-text leaves an image-only link to the run's Images check, so the cached Links
// result must follow whether that check is in the run and which of its criteria are on.
public class LinksRunCacheTests
{
    private const string Page = """<html><body><main><a href="/pricing/"><img src="/a.jpg"></a></main></body></html>""";

    [TestFixture]
    public class GivenOneCacheAcrossRuns
    {
        private ContentCheckRunner _runner = null!;
        private ContentCheckPageModel _model = null!;

        [SetUp]
        public void SetUp()
        {
            var document = new HtmlAgilityPack.HtmlDocument();
            document.LoadHtml(Page);
            _model = ContentCheckPageModel.Build(document);

            var markup = new Mock<IContentCheckMarkupProvider>();
            markup.Setup(m => m.GetMarkupAsync(It.IsAny<ContentCheckMarkupRequest>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new ContentCheckMarkupResult { Success = true, Html = Page });

            // Each link comes from its own link picker, so the editor owns it.
            var values = _model.Links
                .Select(l => new Umbraco.Community.ContentChecks.Core.Fields.ContentCheckFieldValue
                {
                    Alias = "link",
                    PropertyEditorAlias = "Umbraco.MultiUrlPicker",
                    Value = $"[{{\"type\":\"external\",\"url\":\"{l.Node.GetAttributeValue("href", string.Empty)}\"}}]",
                })
                .ToList();
            var attributionBuilder = new Mock<IContentCheckAttributionBuilder>();
            attributionBuilder
                .Setup(b => b.BuildAsync(It.IsAny<IContentCheckSnapshot>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<ContentCheckPageModel>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((IContentCheckSnapshot _, string? culture, string? segment, ContentCheckPageModel model, string? _, CancellationToken _) =>
                    ContentCheckPageAttribution.Build(
                        model, ContentCheckAttributionIndex.Build(values, null, _ => null, _ => null), culture, segment));

            _runner = new ContentCheckRunner(
                new InMemoryContentCheckResultCache(), Mock.Of<IEventAggregator>(), markup.Object, attributionBuilder.Object);
        }

        // When Links runs with Images in the run, then again with alt-present off, on the same page
        [Test]
        public async Task SecondRunWithAltPresentOffReportsTheLinkInsteadOfReusingTheFirst()
        {
            var snapshot = new StampedSnapshot(Guid.NewGuid());

            var first = await _runner.RunAsync(Request(snapshot, ImagesInRun()), CancellationToken.None);
            var second = await _runner.RunAsync(
                Request(snapshot, ImagesInRun("""{"criteria":{"alt-present":{"enabled":false}}}""")), CancellationToken.None);

            Assert.That(HasText(first).Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
            Assert.That(HasText(second).Status, Is.EqualTo(ContentCheckStatus.Fail));
        }

        // When Images is added to the run after a Links-only run
        [Test]
        public async Task ImagesAddedAfterALinksOnlyRunDoesNotReuseTheStaleResult()
        {
            var snapshot = new StampedSnapshot(Guid.NewGuid());

            var linksOnly = await _runner.RunAsync(Request(snapshot), CancellationToken.None);
            var withImages = await _runner.RunAsync(Request(snapshot, ImagesInRun()), CancellationToken.None);

            Assert.That(HasText(linksOnly).Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.That(HasText(withImages).Status, Is.Not.EqualTo(ContentCheckStatus.Fail));
        }

        // When the same run is repeated, the cached result is still reused
        [Test]
        public async Task TheSameRunAgainHitsTheCache()
        {
            var snapshot = new StampedSnapshot(Guid.NewGuid());
            var request = Request(snapshot, ImagesInRun());

            var first = await _runner.RunAsync(request, CancellationToken.None);
            var second = await _runner.RunAsync(request, CancellationToken.None);

            Assert.That(second.Entries.Single(e => e.CheckTypeAlias == "links").Elapsed, Is.EqualTo(TimeSpan.Zero));
            Assert.That(HasText(second).Status, Is.EqualTo(HasText(first).Status));
        }

        private static ContentCheckRunRequest Request(StampedSnapshot snapshot, params ResolvedContentCheck[] others)
            => new() { Content = snapshot, Checks = [LinksInRun(), .. others] };

        private static ContentCheckCriterionResult HasText(ContentCheckReport report)
            => report.Entries.Single(e => e.CheckTypeAlias == "links").Result.Criteria!.Single(c => c.Alias == "has-text");
    }

    private static ResolvedContentCheck LinksInRun()
    {
        var criteria = new ContentCheckCriterionCollection(() =>
            [new HasTextCriterion(), new AltPresentCriterion(), new LinkedImageAltCriterion()]);
        var phraseLists = new ContentCheckPhraseLists(
            Options.Create(new ContentCheckPhraseListOptions { Path = "no-such-folder" }),
            Mock.Of<IHostEnvironment>(h => h.ContentRootPath == Path.GetTempPath()),
            Mock.Of<ILanguageService>(),
            NullLogger<ContentCheckPhraseLists>.Instance);

        return new ResolvedContentCheck
        {
            CheckKey = Guid.NewGuid(),
            CheckType = new LinksCheck(new FakeInfrastructure(), criteria, phraseLists, NullLogger<LinksCheck>.Instance),
            Config = new ContentCheckConfig(),
        };
    }

    // The Images check itself is irrelevant here: only that it is in the run, with this stored config.
    private static ResolvedContentCheck ImagesInRun(string? configJson = null)
        => new()
        {
            CheckKey = Guid.NewGuid(),
            CheckType = new FakeMarkupContentCheck(
                "images",
                ContentCheckCost.Metered,
                ContentCheckKind.Deterministic,
                _ => new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "ok" }),
            Config = new ContentCheckConfig
            {
                Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
            },
        };

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }

    private sealed class StampedSnapshot : IContentCheckSnapshot
    {
        public StampedSnapshot(Guid key) => Key = key;

        public Guid Key { get; }

        public string ContentTypeAlias => "page";

        public int? VersionId => null;

        public string? ContentStamp => "stamp-1";

        public bool HasProperty(string alias) => false;

        public TValue? GetValue<TValue>(string alias, string? culture = null, string? segment = null) => default;
    }
}
