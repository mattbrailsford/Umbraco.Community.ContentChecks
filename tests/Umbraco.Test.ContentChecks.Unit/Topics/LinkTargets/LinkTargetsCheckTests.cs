using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.LinkTargets;

// S10: Link targets
public class LinkTargetsCheckTests
{
    private const string ContentPicker = "Umbraco.ContentPicker";
    private const string MultiUrl = "Umbraco.MultiUrlPicker";
    private const string MediaPicker = "Umbraco.MediaPicker3";
    private const string RichText = "Umbraco.RichText";
    private const string BlockList = "Umbraco.BlockList";
    private const string Treepicker = "Umbraco.MultiNodeTreePicker";

    private static readonly Guid _target = Guid.Parse("11111111-1111-1111-1111-111111111111");

    public class HappyPath
    {
        // AC1. Given a Content Picker pointing at a deleted page
        [TestFixture]
        public class GivenDeletedTarget
        {
            // When Link targets runs
            [Test]
            public async Task TargetExistsFail()
            {
                var result = await Run(new Scenario().Field("hero", ContentPicker, $"umb://document/{_target:N}"));

                var criterion = Criterion(result, "target-exists");
                Assert.Multiple(() =>
                {
                    Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Fail));
                    Assert.That(criterion.Targets.Single().PropertyAlias, Is.EqualTo("hero"));
                    Assert.That(Criterion(result, "target-not-trashed").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                    Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                });
            }
        }

        // AC2. Given a Multi URL Picker link to a page in the recycle bin
        [TestFixture]
        public class GivenTrashedTarget
        {
            // When Link targets runs
            [Test]
            public async Task TargetNotTrashedFail()
            {
                var scenario = new Scenario()
                    .Field("links", MultiUrl, $"[{{\"type\":\"document\",\"unique\":\"{_target}\"}}]")
                    .Document(trashed: true, published: false);

                var result = await Run(scenario);

                Assert.Multiple(() =>
                {
                    Assert.That(Criterion(result, "target-not-trashed").Status, Is.EqualTo(ContentCheckStatus.Fail));
                    Assert.That(Criterion(result, "target-exists").Status, Is.EqualTo(ContentCheckStatus.Pass));
                });
            }
        }

        // AC3. Given a Rich Text local link to a page not published in `en-US`
        [TestFixture]
        public class GivenUnpublishedTarget
        {
            // When Link targets runs for `en-US`
            [Test]
            public async Task TargetPublishedWarn()
            {
                var scenario = new Scenario()
                    .Field("body", RichText, $"<p><a href=\"/{{localLink:{_target}}}\" type=\"document\">x</a></p>")
                    .Document(published: false, variesByCulture: true);

                var result = await Run(scenario, culture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }
        }

        // Given a page that varies by culture and is published in Danish only
        [TestFixture]
        public class GivenPublishedInAnotherCultureOnly
        {
            private static Scenario Build()
                => new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: true, variesByCulture: true, publishedCultures: ["da-DK"]);

            // When Link targets runs for `en-US`
            [Test]
            public async Task TargetPublishedWarnsForTheUnpublishedCulture()
            {
                var result = await Run(Build(), culture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When Link targets runs for `da-DK`
            [Test]
            public async Task TargetPublishedPassesForThePublishedCulture()
            {
                var result = await Run(Build(), culture: "da-DK");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // Given a run with no culture, and a page published in Danish (the default) only
        [TestFixture]
        public class GivenARunWithNoCulture
        {
            private static Scenario Build()
                => new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: true, variesByCulture: true, publishedCultures: ["da-DK"]);

            // When the default language has the page published
            [Test]
            public async Task TargetPublishedPassesInTheDefaultCulture()
            {
                var result = await Run(Build(), culture: null, defaultCulture: "da-DK");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }

            // When the default language does not have it published
            [Test]
            public async Task TargetPublishedWarnsInTheDefaultCulture()
            {
                var result = await Run(Build(), culture: null, defaultCulture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the page is scheduled in the default language
            [Test]
            public async Task ScheduleInTheDefaultCultureCounts()
            {
                var scenario = new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: false, variesByCulture: true, publishedCultures: [])
                    .Scheduled("en-US");

                var result = await Run(scenario, culture: null, defaultCulture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // Given a Media Picker pointing at media in the recycle bin
        [TestFixture]
        public class GivenTrashedMedia
        {
            // When Link targets runs
            [Test]
            public async Task TargetNotTrashedFail()
            {
                var scenario = new Scenario()
                    .Field("image", MediaPicker, $"[{{\"mediaKey\":\"{_target}\"}}]")
                    .Media(trashed: true);

                var result = await Run(scenario);

                Assert.Multiple(() =>
                {
                    Assert.That(Criterion(result, "target-not-trashed").Status, Is.EqualTo(ContentCheckStatus.Fail));
                    Assert.That(Criterion(result, "target-exists").Status, Is.EqualTo(ContentCheckStatus.Pass));
                    Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                });
            }
        }

        // AC4. Given a Media Picker pointing at deleted media
        [TestFixture]
        public class GivenDeletedMedia
        {
            // When Link targets runs
            [Test]
            public async Task TargetExistsFail()
            {
                var result = await Run(new Scenario().Field("image", MediaPicker, $"[{{\"mediaKey\":\"{_target}\"}}]"));

                Assert.That(Criterion(result, "target-exists").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC5. Given a Multinode Treepicker inside a block, pointing at a deleted page
        [TestFixture]
        public class GivenInsideABlock
        {
            // When Link targets runs on the page
            [Test]
            public async Task TargetHasBlockPath()
            {
                var blockKey = Guid.NewGuid();
                var scenario = new Scenario().Block(blockKey, "related", Treepicker, $"umb://document/{_target:N}");

                var result = await Run(scenario);

                var target = Criterion(result, "target-exists").Targets.Single();
                Assert.Multiple(() =>
                {
                    Assert.That(target.PropertyAlias, Is.EqualTo("related"));
                    Assert.That(target.Path!.Select(p => (p.PropertyAlias, p.ElementKey)), Is.EqualTo(new[] { ("blocks", blockKey) }));
                });
            }
        }
    }

    public class SadPath
    {
        // AC6. Given a link to a page scheduled to publish in `en-US`
        [TestFixture]
        public class GivenScheduledToPublish
        {
            // When Link targets runs for `en-US`
            [Test]
            public async Task TargetPublishedPasses()
            {
                var scenario = new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: false, variesByCulture: true)
                    .Scheduled("en-US");

                var result = await Run(scenario, culture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // Given a link to a page scheduled to publish in another culture only
        [TestFixture]
        public class GivenScheduledInAnotherCulture
        {
            // When Link targets runs for `en-US`
            [Test]
            public async Task TargetPublishedWarns()
            {
                var scenario = new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: false, variesByCulture: true)
                    .Scheduled("da-DK");

                var result = await Run(scenario, culture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Warn));
            }

            // When the schedule is for the invariant page
            [Test]
            public async Task InvariantScheduleCountsForAnyCulture()
            {
                var scenario = new Scenario()
                    .Field("hero", ContentPicker, $"umb://document/{_target:N}")
                    .Document(published: false)
                    .Scheduled(Cms.Core.Constants.System.InvariantCulture);

                var result = await Run(scenario, culture: "en-US");

                Assert.That(Criterion(result, "target-published").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC7. Given a property using a custom picker editor
        [TestFixture]
        public class GivenCustomPickerIgnored
        {
            // When Link targets runs
            [Test]
            public async Task PropertyNotChecked()
            {
                var result = await Run(new Scenario().Field("custom", "My.Custom.Picker", $"umb://document/{_target:N}"));

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }
    }

    // R12: the page reads its nested blocks; a cascaded element reads its own properties only.
    public class Cascading
    {
        private readonly ContentCheckElementInstance _inner = new()
        {
            Key = Guid.NewGuid(),
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = "teaser",
            Values = [new ContentCheckElementPropertyValue { Alias = "link", PropertyEditorAlias = ContentPicker, Value = $"umb://document/{_target:N}" }],
        };

        private ContentCheckElementInstance _row = null!;

        [SetUp]
        public void SetUp()
            => _row = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "row",
                Values = [new ContentCheckElementPropertyValue { Alias = "items", PropertyEditorAlias = BlockList, Value = "inner" }],
            };

        private Scenario Build()
        {
            var scenario = new Scenario().Field("rows", BlockList, "outer");
            scenario.Sources.Add(new FakeContentCheckElementSourceByValue(BlockList, new Dictionary<object, IReadOnlyList<ContentCheckElementInstance>>
            {
                ["outer"] = [_row],
                ["inner"] = [_inner],
            }));
            return scenario;
        }

        [Test]
        public async Task PageReportsADeadLinkInANestedBlockOnceWithItsFullPath()
        {
            var result = await Run(Build());

            var target = Criterion(result, "target-exists").Targets.Single();
            Assert.That(target.Path!.Select(s => s.ElementKey), Is.EqualTo(new[] { _row.Key, _inner.Key }));
        }

        [Test]
        public async Task CascadedOuterBlockDoesNotReadItsNestedBlocks()
        {
            var result = await Run(Build(), content: new ContentCheckElementInstanceSnapshot(_row, null));

            Assert.Multiple(() =>
            {
                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                Assert.That(result.Criteria!.SelectMany(c => c.Targets), Is.Empty);
            });
        }

        [Test]
        public async Task PageAndCascadedOuterBlockTogetherReportItOnce()
        {
            var page = await Run(Build());
            var cascaded = await Run(Build(), content: new ContentCheckElementInstanceSnapshot(_row, null));

            var targets = Criterion(page, "target-exists").Targets.Concat(cascaded.Criteria!.SelectMany(c => c.Targets)).ToList();
            Assert.That(targets, Has.Count.EqualTo(1));
        }
    }

    private static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    private static async Task<ContentCheckResult> Run(
        Scenario scenario, string? culture = null, IContentCheckSnapshot? content = null, string? defaultCulture = null)
    {
        var languages = new Mock<ILanguageService>();
        languages.Setup(l => l.GetDefaultIsoCodeAsync()).Returns(Task.FromResult(defaultCulture!));
        var criteria = new ContentCheckCriterionCollection(() =>
            [new TargetExistsCriterion(), new TargetNotTrashedCriterion(), new TargetPublishedCriterion()]);
        var check = new LinkTargetsCheck(
            new FakeInfrastructure(),
            criteria,
            PhraseLists(),
            new ContentCheckFieldReader(
                new ContentCheckElementSourceCollection(() => scenario.Sources), Mock.Of<IContentTypeService>(), languages.Object),
            languages.Object,
            scenario.Contents.Object,
            scenario.Medias.Object,
            NullLogger<LinkTargetsCheck>.Instance);

        return await check.EvaluateAsync(
            new ContentCheckContext { Content = content ?? scenario.Snapshot, Culture = culture },
            new ContentCheckConfig(),
            CancellationToken.None);
    }

    // The built-in lists, read from the embedded files; no site folder exists.
    private static ContentCheckPhraseLists PhraseLists()
        => new(
            Options.Create(new ContentCheckPhraseListOptions { Path = "no-such-folder" }),
            Mock.Of<IHostEnvironment>(h => h.ContentRootPath == Path.GetTempPath()),
            Mock.Of<ILanguageService>(),
            NullLogger<ContentCheckPhraseLists>.Instance);

    private sealed class Scenario
    {
        public Scenario()
        {
            Contents.Setup(c => c.GetByIds(It.IsAny<IEnumerable<Guid>>())).Returns(() => Documents);
            Contents.Setup(c => c.GetContentSchedulesByKeys(It.IsAny<Guid[]>()))
                .Returns(() => ScheduledCultures.Count == 0
                    ? new Dictionary<Guid, IEnumerable<ContentSchedule>>()
                    : new Dictionary<Guid, IEnumerable<ContentSchedule>>
                    {
                        [_target] = ScheduledCultures.Select(c => new ContentSchedule(c, DateTime.UtcNow.AddDays(1), ContentScheduleAction.Release)).ToList(),
                    });
            Medias.Setup(m => m.GetByIds(It.IsAny<IEnumerable<Guid>>())).Returns(() => MediaItems);
        }

        public InMemoryContentCheckSnapshot Snapshot { get; } = new(Guid.NewGuid(), "page");

        public Mock<IContentService> Contents { get; } = new();

        public Mock<IMediaService> Medias { get; } = new();

        public List<IContentCheckElementSource> Sources { get; } = [];

        private List<IContent> Documents { get; } = [];

        private List<string> ScheduledCultures { get; } = [];

        private List<IMedia> MediaItems { get; } = [];

        public Scenario Field(string alias, string editor, object value)
        {
            Snapshot.SetValue(alias, value).SetPropertyEditorAlias(alias, editor);
            return this;
        }

        public Scenario Block(Guid key, string alias, string editor, object value)
        {
            var instance = new ContentCheckElementInstance
            {
                Key = key,
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "teaser",
                Values = [new ContentCheckElementPropertyValue { Alias = alias, PropertyEditorAlias = editor, Value = value }],
            };
            Sources.Add(new FakeContentCheckElementSource(BlockList, elementInstances: [instance]));
            return Field("blocks", BlockList, "raw");
        }

        public Scenario Media(bool trashed)
        {
            var media = new Mock<IMedia>();
            media.SetupGet(m => m.Key).Returns(_target);
            media.SetupGet(m => m.Trashed).Returns(trashed);
            MediaItems.Add(media.Object);
            return this;
        }

        public Scenario Document(bool trashed = false, bool published = true, bool variesByCulture = false, string[]? publishedCultures = null)
        {
            var type = new Mock<ISimpleContentType>();
            type.SetupGet(t => t.Variations).Returns(variesByCulture ? ContentVariation.Culture : ContentVariation.Nothing);
            var document = new Mock<IContent>();
            document.SetupGet(d => d.Key).Returns(_target);
            document.SetupGet(d => d.Trashed).Returns(trashed);
            document.SetupGet(d => d.Published).Returns(published);
            document.SetupGet(d => d.ContentType).Returns(type.Object);
            document.Setup(d => d.IsCulturePublished(It.IsAny<string>()))
                .Returns((string culture) => publishedCultures is null ? published : publishedCultures.Contains(culture));
            Documents.Add(document.Object);
            return this;
        }

        public Scenario Scheduled(string culture)
        {
            ScheduledCultures.Add(culture);
            return this;
        }
    }

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
