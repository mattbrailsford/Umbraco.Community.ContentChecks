using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Web.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// The summary's "blocks publish" and the publish gate must read a missed fail-closed check the same
/// way. Each case runs both over the same live check and stored result and compares them.
/// </summary>
[TestFixture]
public class SummaryAndGateAgreementTests
{
    private const string Stale = "stale";

    // A null stamp argument means "the current stamp"; Stale means a result from an earlier version.
    [TestCase(ContentCheckStatus.NotEvaluated, null, null, ContentCheckNotEvaluatedPolicy.FailClosed, true, false)]
    [TestCase(ContentCheckStatus.NotEvaluated, null, ContentCheckNotEvaluatedReason.ShortCircuited, ContentCheckNotEvaluatedPolicy.FailClosed, true, true)]
    [TestCase(ContentCheckStatus.NotEvaluated, null, null, ContentCheckNotEvaluatedPolicy.FailOpen, false, false)]
    [TestCase(ContentCheckStatus.Pass, null, null, ContentCheckNotEvaluatedPolicy.FailClosed, false, false)]
    [TestCase(ContentCheckStatus.NotEvaluated, Stale, null, ContentCheckNotEvaluatedPolicy.FailClosed, true, false)]
    [TestCase(ContentCheckStatus.NotEvaluated, Stale, ContentCheckNotEvaluatedReason.ShortCircuited, ContentCheckNotEvaluatedPolicy.FailClosed, true, false)]
    [TestCase(ContentCheckStatus.Pass, Stale, null, ContentCheckNotEvaluatedPolicy.FailClosed, true, false)]
    [TestCase(ContentCheckStatus.Pass, Stale, null, ContentCheckNotEvaluatedPolicy.FailOpen, false, false)]
    [TestCase(null, null, null, ContentCheckNotEvaluatedPolicy.FailClosed, true, false)]
    public async Task SummaryAndGateAgree(
        ContentCheckStatus? status,
        string? stamp,
        ContentCheckNotEvaluatedReason? reason,
        ContentCheckNotEvaluatedPolicy policy,
        bool expectedBlocked,
        bool expectedFromSkipped)
    {
        var contentKey = Guid.NewGuid();
        var content = SummaryTestData.Content(contentKey);
        var currentStamp = new ContentCheckSnapshot(content.Object).ContentStamp;
        var check = SummaryTestData.Check(RequirementLevel.Mandatory, notEvaluatedPolicy: policy);
        var target = SummaryTestData.Target(SummaryTestData.RootSnapshot(contentKey), [], check);
        var results = status is null
            ? []
            : new[]
            {
                SummaryTestData.Stored(contentKey, check, status.Value, contentStamp: stamp ?? currentStamp, notEvaluatedReason: reason),
            };

        var guard = new Mock<IGuardResolutionService>();
        guard
            .Setup(g => g.ResolveResponseAsync(It.IsAny<Umbraco.Cms.Core.Models.IContent>(), It.IsAny<RequirementLevel>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(ContentCheckResponse.Block);
        var resolution = SummaryTestData.ResolutionServiceReturning(target);
        var resultService = SummaryTestData.ResultServiceReturning(results);

        var gate = await new ContentCheckPublishGateService(resultService.Object, resolution.Object, guard.Object)
            .EvaluateAsync(content.Object, null, null, null);
        var summary = await new ContentCheckSummaryBuilder(
                resultService.Object,
                resolution.Object,
                guard.Object,
                new Mock<IContentTypeService>().Object,
                new Mock<IDataTypeService>().Object,
                new ContentCheckElementSourceCollection(() => []),
                new ContentCheckSuggestibility())
            .BuildAsync(content.Object, null, null, null, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(gate.IsBlocked, Is.EqualTo(expectedBlocked), "gate");
            Assert.That(summary.BlocksPublish, Is.EqualTo(gate.IsBlocked), "summary agrees with the gate");
            Assert.That(summary.BlocksPublishFromSkipped, Is.EqualTo(expectedFromSkipped), "skipped cause");
            Assert.That(summary.BlocksPublishFromNotEvaluated, Is.EqualTo(expectedBlocked && !expectedFromSkipped), "not-evaluated cause");
        });
    }
}
