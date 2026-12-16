using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.AI.Tools;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Tools;

[TestFixture]
public class RunContentChecksCultureTests
{
    private static readonly Guid _contentKey = Guid.NewGuid();

    private Mock<IContentCheckEvaluationService> _evaluation = null!;
    private Mock<IContentCheckPolicyService> _policies = null!;
    private Mock<IContentCheckAgentPublishAssessor> _assessor = null!;
    private IAITool _tool = null!;

    [SetUp]
    public void SetUp()
    {
        _evaluation = new Mock<IContentCheckEvaluationService>();
        _policies = new Mock<IContentCheckPolicyService>();
        _policies.Setup(p => p.GetAllPoliciesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Blocks when any must-fix entry is in the report it is given, so the tool's merge is what is tested.
        _assessor = new Mock<IContentCheckAgentPublishAssessor>();
        _assessor
            .Setup(a => a.AssessAsync(It.IsAny<IContent>(), It.IsAny<ContentCheckAggregateReport>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent _, ContentCheckAggregateReport r, CancellationToken _) =>
                new AgentPublishAssessment(RunContentChecksEntries.Count(r).MustFix > 0, null));

        var authorizer = new Mock<IUmbracoWriteAuthorizer>();
        authorizer
            .Setup(a => a.AuthorizeContentAsync(ActionUpdate.ActionLetter, _contentKey, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));
        var tracker = new Mock<IContentCheckAgentRoundTracker>();
        tracker
            .Setup(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns(new ContentCheckAgentRoundStatus { Round = 1, MaxRounds = 5 });
        var contentService = new Mock<IContentService>();

        _tool = new RunContentChecksTool(
            authorizer.Object,
            contentService.Object,
            _evaluation.Object,
            tracker.Object,
            _assessor.Object,
            new RunContentChecksEntryMapper(
                _policies.Object,
                new ContentCheckCollection(() => []),
                Mock.Of<IContentTypeService>(),
                Mock.Of<IDataTypeService>(),
                new ContentCheckElementSourceCollection(() => [])));
        _contentService = contentService;
    }

    private Mock<IContentService> _contentService = null!;

    private void Content(ContentVariation variation, params string[] cultures)
    {
        var contentType = new Mock<ISimpleContentType>();
        contentType.SetupGet(t => t.Variations).Returns(variation);
        var content = new Mock<IContent>();
        content.SetupGet(c => c.Key).Returns(_contentKey);
        content.SetupGet(c => c.ContentType).Returns(contentType.Object);
        content.SetupGet(c => c.AvailableCultures).Returns(cultures);
        _contentService.Setup(s => s.GetById(_contentKey)).Returns(content.Object);
    }

    // A report with the given number of must-fix failures and suggestions, none targeting a property.
    private void Evaluates(string? culture, int mustFix, int suggestions = 0) =>
        _evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), culture, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContentCheckAggregateReport
            {
                ContentKey = _contentKey,
                Entries =
                [
                    .. Enumerable.Repeat(Entry(RequirementLevel.Mandatory, ContentCheckStatus.Fail), mustFix),
                    .. Enumerable.Repeat(Entry(RequirementLevel.Recommended, ContentCheckStatus.Fail), suggestions),
                ],
            });

    private static ContentCheckAggregateReportEntry Entry(RequirementLevel level, ContentCheckStatus status) =>
        new()
        {
            Path = [],
            Entry = new ContentCheckReportEntry
            {
                CheckTypeAlias = "alias",
                CheckKey = Guid.NewGuid(),
                RequirementLevel = level,
                Result = new ContentCheckResult { Status = status, Message = "m" },
            },
        };

    private async Task<RunContentChecksResult> RunAsync(string? culture = null) =>
        (RunContentChecksResult)await _tool.ExecuteAsync(new RunContentChecksArgs(_contentKey, culture));

    [Test]
    public async Task NoCulture_OnVariantPage_ReportsEveryCultureAndBlocksWhenAnyHasMustFix()
    {
        Content(ContentVariation.Culture, "en", "da");
        Evaluates("en", mustFix: 0, suggestions: 1);
        Evaluates("da", mustFix: 2);

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.Entries.Select(e => e.Culture), Is.EquivalentTo(new[] { "en", "da", "da" }));
            Assert.That(result.MustFixCount, Is.EqualTo(2));
            Assert.That(result.SuggestionCount, Is.EqualTo(1));
            Assert.That(result.PublishBlocked, Is.True);
            Assert.That(result.OtherCulturesWithMustFix, Is.Empty);
        });
    }

    [Test]
    public async Task NoCulture_OnVariantPage_IsNotBlockedWhenEveryCultureIsClear()
    {
        Content(ContentVariation.Culture, "en", "da");
        Evaluates("en", mustFix: 0);
        Evaluates("da", mustFix: 0, suggestions: 1);

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.PublishBlocked, Is.False);
            Assert.That(result.Entries, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task WithCulture_OnVariantPage_ReportsThatCultureAndListsOthersWithMustFix()
    {
        Content(ContentVariation.Culture, "en", "da", "de");
        Evaluates("en", mustFix: 0, suggestions: 1);
        Evaluates("da", mustFix: 2);
        Evaluates("de", mustFix: 0, suggestions: 3);

        var result = await RunAsync("en");

        Assert.Multiple(() =>
        {
            Assert.That(result.Entries.Select(e => e.Culture), Is.EqualTo(new[] { "en" }));
            Assert.That(result.MustFixCount, Is.Zero);
            Assert.That(result.PublishBlocked, Is.False);
            Assert.That(result.OtherCulturesWithMustFix, Is.EqualTo(new[] { new OtherCultureMustFix("da", 2) }));
        });
    }

    [Test]
    public async Task WithCulture_OnVariantPage_GivesAnEmptyListWhenNoOtherCultureHasMustFix()
    {
        Content(ContentVariation.Culture, "en", "da");
        Evaluates("en", mustFix: 1);
        Evaluates("da", mustFix: 0, suggestions: 2);

        var result = await RunAsync("en");

        Assert.That(result.OtherCulturesWithMustFix, Is.Empty);
    }

    [Test]
    public async Task OnInvariantPage_EvaluatesOnceAsBefore()
    {
        Content(ContentVariation.Nothing);
        Evaluates(null, mustFix: 1);

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(1));
            Assert.That(result.OtherCulturesWithMustFix, Is.Empty);
        });
        _evaluation.Verify(
            e => e.EvaluateAsync(It.IsAny<IContent>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<IProgress<ContentCheckEvaluationProgress>?>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }
}
