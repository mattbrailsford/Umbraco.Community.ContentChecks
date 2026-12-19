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

    private static ContentCheckLocationStep Step(string alias, Guid key) => new() { PropertyAlias = alias, ElementKey = key };

    [Test]
    public void IsPrefixOf_IsTrueWhenEveryStepMatchesInPropertyAndElement()
    {
        var key = Guid.NewGuid();

        Assert.That(ContentCheckLocations.IsPrefixOf([Step("rows", key)], [Step("rows", key), Step("items", Guid.NewGuid())]), Is.True);
    }

    [Test]
    public void IsPrefixOf_IsFalseWhenTheElementMatchesUnderAnotherProperty()
    {
        var key = Guid.NewGuid();

        Assert.That(ContentCheckLocations.IsPrefixOf([Step("sidebar", key)], [Step("rows", key)]), Is.False);
    }

    [Test]
    public void IsPrefixOf_IsFalseWhenThePrefixIsLonger()
    {
        var key = Guid.NewGuid();

        Assert.That(ContentCheckLocations.IsPrefixOf([Step("rows", key), Step("items", key)], [Step("rows", key)]), Is.False);
    }

    [Test]
    public void IsPrefixOf_IsTrueForTheEmptyPrefix()
        => Assert.That(ContentCheckLocations.IsPrefixOf([], [Step("rows", Guid.NewGuid())]), Is.True);
}
