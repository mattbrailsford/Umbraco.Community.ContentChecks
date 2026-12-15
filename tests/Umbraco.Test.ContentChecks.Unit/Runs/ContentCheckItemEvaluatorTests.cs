using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;
using Umbraco.Community.ContentChecks.Web.Runs;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Runs;

[TestFixture]
public class ContentCheckItemEvaluatorTests
{
    private ContentCheckResultService _results = null!;
    private ContentCheckItemEvaluator _evaluator = null!;

    [SetUp]
    public void SetUp()
    {
        _results = new ContentCheckResultService(new InMemoryContentCheckResultRepository());
        var evaluation = new Mock<IContentCheckEvaluationService>();
        evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<IProgress<ContentCheckEvaluationProgress>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent c, string? culture, string? _, IProgress<ContentCheckEvaluationProgress>? _, CancellationToken _) => new ContentCheckAggregateReport
            {
                ContentKey = c.Key,
                ContentStamp = "stamp",
                Entries = [new ContentCheckAggregateReportEntry { Path = [], Entry = EntryFor(culture) }],
            });

        var languages = new Mock<ILanguageService>();
        languages.Setup(l => l.GetDefaultIsoCodeAsync()).ReturnsAsync("en-US");
        _evaluator = new ContentCheckItemEvaluator(evaluation.Object, _results, languages.Object);
    }

    [Test]
    public async Task AVariantPageStoresItsResultsPerCultureSoTheyCanBeReadByCulture()
    {
        var content = Content(ContentVariation.Culture, "da-DK", "en-US");

        await _evaluator.EvaluateAndStoreAsync(content.Object, null, CancellationToken.None);

        var danish = await _results.GetByContentKeyAsync(content.Object.Key, "da-DK");
        var english = await _results.GetByContentKeyAsync(content.Object.Key, "en-US");
        Assert.Multiple(() =>
        {
            Assert.That(danish.Select(r => r.Result.Message), Is.EqualTo(new[] { "da-DK" }));
            Assert.That(english.Select(r => r.Result.Message), Is.EqualTo(new[] { "en-US" }));
        });
    }

    [Test]
    public async Task AnInvariantPageStoresItsResultsWithNoCulture()
    {
        var content = Content(ContentVariation.Nothing);

        await _evaluator.EvaluateAndStoreAsync(content.Object, null, CancellationToken.None);

        var stored = await _results.GetByContentKeyAsync(content.Object.Key);
        Assert.That(stored.Select(r => r.Result.Message), Is.EqualTo(new[] { string.Empty }));
    }

    [Test]
    public async Task TheDefaultCulturesReportIsTheOneReturnedForAVariantPage()
    {
        var content = Content(ContentVariation.Culture, "da-DK", "en-US");

        var report = await _evaluator.EvaluateAndStoreAsync(content.Object, null, CancellationToken.None);

        Assert.That(report.Entries.Single().Entry.Result.Message, Is.EqualTo("en-US"));
    }

    [Test]
    public async Task ProgressForAVariantPageCountsAcrossItsCulturesAndNeverReachesTheEndEarly()
    {
        var evaluation = new Mock<IContentCheckEvaluationService>();
        evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<IProgress<ContentCheckEvaluationProgress>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent c, string? culture, string? _, IProgress<ContentCheckEvaluationProgress>? p, CancellationToken _) =>
            {
                p!.Report(new ContentCheckEvaluationProgress { TargetsTotal = 2, TargetsCompleted = 0 });
                p.Report(new ContentCheckEvaluationProgress { TargetsTotal = 2, TargetsCompleted = 2 });
                return new ContentCheckAggregateReport { ContentKey = c.Key, ContentStamp = "stamp", Entries = [] };
            });
        var languages = new Mock<ILanguageService>();
        languages.Setup(l => l.GetDefaultIsoCodeAsync()).ReturnsAsync("en-US");
        var evaluator = new ContentCheckItemEvaluator(evaluation.Object, _results, languages.Object);
        var seen = new List<(int Done, int Total)>();

        await evaluator.EvaluateAndStoreAsync(
            Content(ContentVariation.Culture, "da-DK", "en-US").Object,
            new InlineProgress(p => seen.Add((p.TargetsCompleted, p.TargetsTotal))),
            CancellationToken.None);

        Assert.That(seen, Is.EqualTo(new[] { (0, 4), (2, 4), (2, 4), (4, 4) }));
    }

    [Test]
    public async Task ACultureWithNoTargetsInTheMiddleNeverMakesProgressReadAsFinishedEarly()
    {
        var totals = new Queue<int>([2, 0, 2]);
        var evaluation = new Mock<IContentCheckEvaluationService>();
        evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<IProgress<ContentCheckEvaluationProgress>?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent c, string? culture, string? _, IProgress<ContentCheckEvaluationProgress>? p, CancellationToken _) =>
            {
                var total = totals.Dequeue();
                p!.Report(new ContentCheckEvaluationProgress { TargetsTotal = total, TargetsCompleted = 0 });
                p.Report(new ContentCheckEvaluationProgress { TargetsTotal = total, TargetsCompleted = total });
                return new ContentCheckAggregateReport { ContentKey = c.Key, ContentStamp = "stamp", Entries = [] };
            });
        var languages = new Mock<ILanguageService>();
        languages.Setup(l => l.GetDefaultIsoCodeAsync()).ReturnsAsync("en-US");
        var evaluator = new ContentCheckItemEvaluator(evaluation.Object, _results, languages.Object);
        var seen = new List<(int Done, int Total)>();

        await evaluator.EvaluateAndStoreAsync(
            Content(ContentVariation.Culture, "a", "b", "c").Object,
            new InlineProgress(p => seen.Add((p.TargetsCompleted, p.TargetsTotal))),
            CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(seen.SkipLast(1).Where(p => p.Done == p.Total), Is.Empty);
            Assert.That(seen.Last(), Is.EqualTo((4, 4)));
        });
    }

    private sealed class InlineProgress(Action<ContentCheckEvaluationProgress> report) : IProgress<ContentCheckEvaluationProgress>
    {
        public void Report(ContentCheckEvaluationProgress value) => report(value);
    }

    private static ContentCheckReportEntry EntryFor(string? culture) => new()
    {
        CheckKey = Guid.NewGuid(),
        CheckTypeAlias = "any",
        RequirementLevel = RequirementLevel.Recommended,
        Result = new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = culture ?? string.Empty },
    };

    private static Mock<IContent> Content(ContentVariation variation, params string[] cultures)
    {
        var content = ContentTestFactory.Content(Guid.NewGuid());
        var simpleType = new Mock<ISimpleContentType>();
        simpleType.SetupGet(t => t.Variations).Returns(variation);
        content.SetupGet(c => c.ContentType).Returns(simpleType.Object);
        content.SetupGet(c => c.AvailableCultures).Returns(cultures);
        return content;
    }
}
