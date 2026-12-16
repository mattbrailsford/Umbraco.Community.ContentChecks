using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Community.ContentChecks.AI.Tools;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Tests.Unit.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Tools;

[TestFixture]
public class AgentPublishAssessorTests
{
    private static readonly Guid _userKey = Guid.NewGuid();

    private static Mock<IGuardResolutionService> GuardBlockingFrom(RequirementLevel blockAt)
    {
        var guard = new Mock<IGuardResolutionService>();
        guard
            .Setup(g => g.ResolveResponseAsync(It.IsAny<IContent>(), It.IsAny<RequirementLevel>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IContent _, RequirementLevel level, Guid? _, CancellationToken _) =>
                level >= blockAt ? ContentCheckResponse.Block : ContentCheckResponse.Warn);
        return guard;
    }

    private static Mock<IGuardCoverage> Coverage(bool hasGuard)
    {
        var coverage = new Mock<IGuardCoverage>();
        coverage.Setup(c => c.HasGuardAsync(It.IsAny<IContent>(), It.IsAny<CancellationToken>())).ReturnsAsync(hasGuard);
        return coverage;
    }

    private static Mock<IBackOfficeSecurityAccessor> User(Guid? key)
    {
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        if (key is null)
        {
            return accessor;
        }

        var user = new Mock<IUser>();
        user.SetupGet(u => u.Key).Returns(key.Value);
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(s => s.CurrentUser).Returns(user.Object);
        accessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
        return accessor;
    }

    private static ContentCheckAggregateReport Report(
        ContentCheckStatus status, RequirementLevel level, ContentCheckNotEvaluatedPolicy policy, Guid contentKey, Guid checkKey) =>
        new()
        {
            ContentKey = contentKey,
            Entries =
            [
                new ContentCheckAggregateReportEntry
                {
                    Path = [],
                    Entry = new ContentCheckReportEntry
                    {
                        CheckTypeAlias = "fake-check",
                        CheckKey = checkKey,
                        RequirementLevel = level,
                        NotEvaluatedPolicy = policy,
                        Result = new ContentCheckResult { Status = status, Message = "m" },
                    },
                },
            ],
        };

    private static AgentPublishAssessor Assessor(IGuardResolutionService guard, bool hasGuard, Guid? userKey) =>
        new(guard, Coverage(hasGuard).Object, User(userKey).Object);

    [Test]
    public async Task Blocked_When_A_Failing_Level_Is_Blocked_For_The_User()
    {
        var content = SummaryTestData.Content(Guid.NewGuid());
        var report = Report(ContentCheckStatus.Fail, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen, content.Object.Key, Guid.NewGuid());

        var result = await Assessor(GuardBlockingFrom(RequirementLevel.Mandatory).Object, true, _userKey).AssessAsync(content.Object, report, default);

        Assert.That(result.Blocked, Is.True);
    }

    [Test]
    public async Task Not_Blocked_When_The_Guard_Only_Warns_At_That_Level()
    {
        var content = SummaryTestData.Content(Guid.NewGuid());
        var report = Report(ContentCheckStatus.Fail, RequirementLevel.Recommended, ContentCheckNotEvaluatedPolicy.FailOpen, content.Object.Key, Guid.NewGuid());

        var result = await Assessor(GuardBlockingFrom(RequirementLevel.Mandatory).Object, true, _userKey).AssessAsync(content.Object, report, default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Blocked, Is.False);
            Assert.That(result.Reason, Is.Null);
        });
    }

    [Test]
    public async Task Not_Blocked_And_Says_So_When_No_Guard_Covers_The_Content()
    {
        var content = SummaryTestData.Content(Guid.NewGuid());
        var report = Report(ContentCheckStatus.Fail, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen, content.Object.Key, Guid.NewGuid());
        var guard = GuardBlockingFrom(RequirementLevel.Optional);

        var result = await Assessor(guard.Object, false, _userKey).AssessAsync(content.Object, report, default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Blocked, Is.False);
            Assert.That(result.Reason, Does.Contain("No guard"));
        });
    }

    [Test]
    public async Task Unknown_When_There_Is_No_User()
    {
        var content = SummaryTestData.Content(Guid.NewGuid());
        var report = Report(ContentCheckStatus.Fail, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen, content.Object.Key, Guid.NewGuid());

        var result = await Assessor(GuardBlockingFrom(RequirementLevel.Optional).Object, true, null).AssessAsync(content.Object, report, default);

        Assert.Multiple(() =>
        {
            Assert.That(result.Blocked, Is.Null);
            Assert.That(result.Reason, Is.Not.Null);
        });
    }

    [Test]
    public async Task Asks_The_Guard_About_The_Calling_User_Only()
    {
        var content = SummaryTestData.Content(Guid.NewGuid());
        var report = Report(ContentCheckStatus.Fail, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen, content.Object.Key, Guid.NewGuid());
        var guard = GuardBlockingFrom(RequirementLevel.Mandatory);

        await Assessor(guard.Object, true, _userKey).AssessAsync(content.Object, report, default);

        guard.Verify(g => g.ResolveResponseAsync(content.Object, RequirementLevel.Mandatory, _userKey, It.IsAny<CancellationToken>()), Times.Once);
    }

    // The same result, once stored, must read the same way through the real publish gate.
    [TestCase(ContentCheckStatus.Fail, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen)]
    [TestCase(ContentCheckStatus.Fail, RequirementLevel.Recommended, ContentCheckNotEvaluatedPolicy.FailOpen)]
    [TestCase(ContentCheckStatus.Fail, RequirementLevel.Optional, ContentCheckNotEvaluatedPolicy.FailOpen)]
    [TestCase(ContentCheckStatus.Warn, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen)]
    [TestCase(ContentCheckStatus.Pass, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailClosed)]
    [TestCase(ContentCheckStatus.NotEvaluated, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailClosed)]
    [TestCase(ContentCheckStatus.NotEvaluated, RequirementLevel.Mandatory, ContentCheckNotEvaluatedPolicy.FailOpen)]
    [TestCase(ContentCheckStatus.NotEvaluated, RequirementLevel.Recommended, ContentCheckNotEvaluatedPolicy.FailClosed)]
    public async Task Agrees_With_The_Publish_Gate(ContentCheckStatus status, RequirementLevel level, ContentCheckNotEvaluatedPolicy policy)
    {
        foreach (var blockAt in new[] { RequirementLevel.Mandatory, RequirementLevel.Recommended })
        {
            await AssertAgreesAsync(status, level, policy, blockAt);
        }
    }

    private static async Task AssertAgreesAsync(
        ContentCheckStatus status, RequirementLevel level, ContentCheckNotEvaluatedPolicy policy, RequirementLevel blockAt)
    {
        var contentKey = Guid.NewGuid();
        var content = SummaryTestData.Content(contentKey);
        var check = SummaryTestData.Check(level, notEvaluatedPolicy: policy);
        var report = Report(status, level, policy, contentKey, check.CheckKey);
        var stamp = new ContentCheckSnapshot(content.Object).ContentStamp;
        var guard = GuardBlockingFrom(blockAt);

        var gate = await new ContentCheckPublishGateService(
                SummaryTestData.ResultServiceReturning(SummaryTestData.Stored(contentKey, check, status, contentStamp: stamp)).Object,
                SummaryTestData.ResolutionServiceReturning(SummaryTestData.Target(SummaryTestData.RootSnapshot(contentKey), [], check)).Object,
                guard.Object)
            .EvaluateAsync(content.Object, null, null, _userKey);
        var assessed = await Assessor(guard.Object, true, _userKey).AssessAsync(content.Object, report, default);

        Assert.That(assessed.Blocked, Is.EqualTo(gate.IsBlocked), $"guard blocks from {blockAt}");
    }
}
