using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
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
    private Mock<ILanguageService> _languages = null!;
    private IAITool _tool = null!;

    [SetUp]
    public void SetUp()
    {
        _evaluation = new Mock<IContentCheckEvaluationService>();
        _languages = new Mock<ILanguageService>();
        _languages.Setup(l => l.GetDefaultIsoCodeAsync()).ReturnsAsync("en");
        _policies = new Mock<IContentCheckPolicyService>();
        _policies.Setup(p => p.GetAllPoliciesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Blocks when any must-fix entry is in the report it is given, so the tool's merge is what is tested.
        _assessor = new Mock<IContentCheckAgentPublishAssessor>();
        _assessor
            .Setup(a => a.AssessAsync(It.IsAny<IContent>(), It.IsAny<ContentCheckAggregateReport>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent _, ContentCheckAggregateReport r, CancellationToken _) =>
                new AgentPublishAssessment(RunContentChecksEntries.Count(r).MustFix > 0, null));

        _authorizer = new Mock<IUmbracoWriteAuthorizer>();
        _authorizer
            .Setup(a => a.AuthorizeContentAsync(ActionUpdate.ActionLetter, _contentKey, null))
            .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));
        _tracker = new Mock<IContentCheckAgentRoundTracker>();
        _tracker
            .Setup(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()))
            .Returns(new ContentCheckAgentRoundStatus { Round = 1, MaxRounds = 5 });
        _contentService = new Mock<IContentService>();
        _tool = BuildTool(_assessor.Object);
    }

    private IAITool BuildTool(IContentCheckAgentPublishAssessor assessor) =>
        new RunContentChecksTool(
            _authorizer.Object,
            _contentService.Object,
            _languages.Object,
            _evaluation.Object,
            _tracker.Object,
            assessor,
            new RunContentChecksEntryMapper(
                _policies.Object,
                new ContentCheckCollection(() => []),
                Mock.Of<IContentTypeService>(),
                Mock.Of<IDataTypeService>(),
                new ContentCheckElementSourceCollection(() => [])));

    private Mock<IUmbracoWriteAuthorizer> _authorizer = null!;
    private Mock<IContentCheckAgentRoundTracker> _tracker = null!;
    private Mock<IContentService> _contentService = null!;

    private void Content(ContentVariation variation, params string[] cultures) =>
        Content(variation, [], cultures);

    // sharedProperties are page properties that do not vary by culture; "title" varies.
    private void Content(ContentVariation variation, string[] sharedProperties, params string[] cultures)
    {
        var contentType = new Mock<ISimpleContentType>();
        contentType.SetupGet(t => t.Variations).Returns(variation);
        var content = new Mock<IContent>();
        content.SetupGet(c => c.Key).Returns(_contentKey);
        content.SetupGet(c => c.ContentType).Returns(contentType.Object);
        content.SetupGet(c => c.AvailableCultures).Returns(cultures);
        IEnumerable<IProperty> properties =
            [.. sharedProperties.Select(a => Property(a, ContentVariation.Nothing)), Property("title", ContentVariation.Culture)];
        content.SetupGet(c => c.Properties).Returns(new PropertyCollection(properties));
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

    private static IProperty Property(string alias, ContentVariation variation)
    {
        var type = new Mock<IPropertyType>();
        type.SetupGet(t => t.Alias).Returns(alias);
        type.SetupGet(t => t.Variations).Returns(variation);
        var property = new Mock<IProperty>();
        property.SetupGet(p => p.Alias).Returns(alias);
        property.SetupGet(p => p.PropertyType).Returns(type.Object);
        return property.Object;
    }

    // One report whose entries target the given property (stamped with the run's culture, as checks do).
    private void EvaluatesTargeting(string culture, params (string Alias, RequirementLevel Level)[] failures) =>
        _evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), culture, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContentCheckAggregateReport
            {
                ContentKey = _contentKey,
                Entries = [.. failures.Select(f => Targeting(f.Alias, f.Level, culture))],
            });

    private static ContentCheckAggregateReportEntry Targeting(string alias, RequirementLevel level, string culture) =>
        new()
        {
            Path = [],
            Entry = new ContentCheckReportEntry
            {
                CheckTypeAlias = "alias",
                CheckKey = Guid.NewGuid(),
                RequirementLevel = level,
                Result = new ContentCheckResult
                {
                    Status = ContentCheckStatus.Fail,
                    Message = "m",
                    Targets = [new ContentCheckTarget { PropertyAlias = alias, Culture = culture }],
                },
            },
        };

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

    [Test]
    public async Task NoCulture_SharedPropertyResultIsReportedAndCountedOnce_WithNoCulture()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        EvaluatesTargeting("en", ("siteName", RequirementLevel.Mandatory), ("title", RequirementLevel.Mandatory));
        EvaluatesTargeting("da", ("siteName", RequirementLevel.Mandatory), ("title", RequirementLevel.Mandatory));

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(3));
            Assert.That(result.Entries.Select(e => (e.Path![0].Alias, e.Culture)), Is.EquivalentTo(new (string?, string?)[]
            {
                ("siteName", null), ("title", "en"), ("title", "da"),
            }));
        });
    }

    [Test]
    public async Task WithCulture_OtherCultureCountsOnlyItsOwnMustFix_NotSharedOnes()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        EvaluatesTargeting("en", ("siteName", RequirementLevel.Mandatory));
        EvaluatesTargeting("da", ("siteName", RequirementLevel.Mandatory), ("title", RequirementLevel.Mandatory));

        var result = await RunAsync("en");

        Assert.That(result.OtherCulturesWithMustFix, Is.EqualTo(new[] { new OtherCultureMustFix("da", 1) }));
    }

    [Test]
    public async Task WithCulture_OtherCultureWithOnlySharedMustFix_IsNotListed()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        EvaluatesTargeting("en", ("siteName", RequirementLevel.Mandatory));
        EvaluatesTargeting("da", ("siteName", RequirementLevel.Mandatory));

        var result = await RunAsync("en");

        Assert.That(result.OtherCulturesWithMustFix, Is.Empty);
    }

    [Test]
    public async Task NoCulture_OnVariantPageWithNoAvailableCultures_UsesTheDefaultLanguage()
    {
        Content(ContentVariation.Culture);
        Evaluates("en", mustFix: 1);

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(1));
            Assert.That(result.Entries.Single().Culture, Is.EqualTo("en"));
        });
        _evaluation.Verify(
            e => e.EvaluateAsync(It.IsAny<IContent>(), null, It.IsAny<string?>(), It.IsAny<IProgress<ContentCheckEvaluationProgress>?>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private static ContentCheckAggregateReportEntry Nested(string topAlias, string innerAlias, string culture) =>
        new()
        {
            Path = [new ContentCheckLocationStep { PropertyAlias = topAlias, ElementKey = Guid.NewGuid() }],
            Entry = new ContentCheckReportEntry
            {
                CheckTypeAlias = "alias",
                CheckKey = Guid.NewGuid(),
                RequirementLevel = RequirementLevel.Mandatory,
                Result = new ContentCheckResult
                {
                    Status = ContentCheckStatus.Fail,
                    Message = "m",
                    Targets = [new ContentCheckTarget { PropertyAlias = innerAlias, Culture = culture }],
                },
            },
        };

    private void EvaluatesReport(string culture, params ContentCheckAggregateReportEntry[] entries) =>
        _evaluation
            .Setup(e => e.EvaluateAsync(It.IsAny<IContent>(), culture, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ContentCheckAggregateReport { ContentKey = _contentKey, Entries = entries });

    // The real assessor, over a guard covering the page that blocks Mandatory failures.
    private IAITool GuardedTool()
    {
        var guard = new Mock<IGuardResolutionService>();
        guard
            .Setup(g => g.ResolveResponseAsync(It.IsAny<IContent>(), It.IsAny<RequirementLevel>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent _, RequirementLevel level, Guid? _, CancellationToken _) =>
                level == RequirementLevel.Mandatory ? ContentCheckResponse.Block : ContentCheckResponse.Warn);
        var coverage = new Mock<IGuardCoverage>();
        coverage.Setup(c => c.HasGuardAsync(It.IsAny<IContent>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var user = new Mock<IUser>();
        user.SetupGet(u => u.Key).Returns(Guid.NewGuid());
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(x => x.CurrentUser).Returns(user.Object);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
        return BuildTool(new AgentPublishAssessor(guard.Object, coverage.Object, accessor.Object));
    }

    [Test]
    public async Task NoCulture_BlockFailureUnderInvariantProperty_IsKeptPerCultureAndBlocksPublishing()
    {
        // Block fields can vary by culture even under an invariant block property.
        Content(ContentVariation.Culture, ["rows"], "en", "da");
        EvaluatesReport("en");
        EvaluatesReport("da", Nested("rows", "heading", "da"));

        var result = (RunContentChecksResult)await GuardedTool().ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(1));
            Assert.That(result.PublishBlocked, Is.True);
        });
    }

    [Test]
    public async Task WithCulture_BlockFailureUnderInvariantProperty_CountsForTheOtherCulture()
    {
        Content(ContentVariation.Culture, ["rows"], "en", "da");
        EvaluatesReport("en");
        EvaluatesReport("da", Nested("rows", "heading", "da"));

        var result = await RunAsync("en");

        Assert.That(result.OtherCulturesWithMustFix, Is.EqualTo(new[] { new OtherCultureMustFix("da", 1) }));
    }

    [Test]
    public async Task NoCulture_SharedFailureOnlyInFirstPass_StillBlocksPublishingOnceWithAGuard()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        EvaluatesTargeting("en", ("siteName", RequirementLevel.Mandatory));
        EvaluatesTargeting("da", ("siteName", RequirementLevel.Mandatory));

        var result = (RunContentChecksResult)await GuardedTool().ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(1));
            Assert.That(result.PublishBlocked, Is.True);
        });
    }

    [Test]
    public async Task NoCulture_WholePageResults_AreCountedPerCulture()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        Evaluates("en", mustFix: 1);
        Evaluates("da", mustFix: 1);

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(2));
            Assert.That(result.Entries.Select(e => e.Culture), Is.EquivalentTo(new[] { "en", "da" }));
        });
    }

    [Test]
    public async Task NoCulture_MixedTargetResult_IsCountedPerCultureAndKeepsItsCulture()
    {
        Content(ContentVariation.Culture, ["siteName"], "en", "da");
        static ContentCheckAggregateReportEntry Mixed(string culture) =>
            new()
            {
                Path = [],
                Entry = new ContentCheckReportEntry
                {
                    CheckTypeAlias = "alias",
                    CheckKey = Guid.NewGuid(),
                    RequirementLevel = RequirementLevel.Mandatory,
                    Result = new ContentCheckResult
                    {
                        Status = ContentCheckStatus.Fail,
                        Message = "m",
                        Targets =
                        [
                            new ContentCheckTarget { PropertyAlias = "siteName", Culture = culture },
                            new ContentCheckTarget { PropertyAlias = "title", Culture = culture },
                        ],
                    },
                },
            };
        EvaluatesReport("en", Mixed("en"));
        EvaluatesReport("da", Mixed("da"));

        var result = await RunAsync();

        Assert.Multiple(() =>
        {
            Assert.That(result.MustFixCount, Is.EqualTo(2));
            Assert.That(result.Entries.Where(e => e.Path![0].Alias == "siteName").Select(e => e.Culture), Is.EquivalentTo(new[] { "en", "da" }));
        });
    }
}
