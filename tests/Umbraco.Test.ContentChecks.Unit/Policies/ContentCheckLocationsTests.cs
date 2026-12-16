using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Tests.Unit.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Policies;

[TestFixture]
public class ContentCheckLocationsTests
{
    private static (ContentCheckResolvedTarget Target, ResolvedContentCheck Check) Live()
    {
        var check = SummaryTestData.Check(notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
        return (SummaryTestData.Target(SummaryTestData.RootSnapshot(Guid.NewGuid()), [], check), check);
    }

    [Test]
    public void Reconcile_NullStampMatchesNullStamp()
    {
        var (target, check) = Live();
        var stored = SummaryTestData.Stored(Guid.NewGuid(), check, ContentCheckStatus.Pass, contentStamp: null);

        var reconciled = ContentCheckLocations.Reconcile([target], [stored], currentStamp: null).Single();

        Assert.That(reconciled.Fresh, Is.SameAs(stored));
    }

    [Test]
    public void Reconcile_NullStampDoesNotMatchANonNullStamp()
    {
        var (target, check) = Live();
        var stored = SummaryTestData.Stored(Guid.NewGuid(), check, ContentCheckStatus.Pass, contentStamp: null);

        var reconciled = ContentCheckLocations.Reconcile([target], [stored], currentStamp: "1000").Single();

        Assert.That(reconciled.Fresh, Is.Null);
    }

    [Test]
    public void Reconcile_StaleNotEvaluatedIsAMissWithNoFreshResult()
    {
        var (target, check) = Live();
        var stored = SummaryTestData.Stored(Guid.NewGuid(), check, ContentCheckStatus.NotEvaluated, contentStamp: "old");

        var reconciled = ContentCheckLocations.Reconcile([target], [stored], currentStamp: "1000").Single();

        Assert.Multiple(() =>
        {
            Assert.That(reconciled.Fresh, Is.Null);
            Assert.That(reconciled.IsMissedFailClosed, Is.True);
            Assert.That(reconciled.IsSkipped, Is.False);
        });
    }
}
