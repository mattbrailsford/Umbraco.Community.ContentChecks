// SUM-1 — The summary knows the page's state
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

public class CheckSummaryStateTests
{
    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenADocumentThatNoPolicyResolvesAnyChecksFor : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            Arrange([]);
        }

        [Test]
        [Ignore("Pending")]
        public void TheStateIsNoChecks()
        {
            // Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.NoChecks));
            Assert.Fail("Pending: summary.State is NoChecks");
        }
    }

    [TestFixture]
    public class GivenADocumentWithResolvedChecksAndNoStoredResults : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            Arrange([Target(Root, [], Check(RequirementLevel.Mandatory))]);
        }

        [Test]
        [Ignore("Pending")]
        public void TheStateIsNeverChecked()
        {
            // Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.NeverChecked));
            Assert.Fail("Pending: summary.State is NeverChecked");
        }
    }

    [TestFixture]
    public class GivenADocumentWithResolvedChecksAndStoredResults : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Pass));
        }

        [Test]
        [Ignore("Pending")]
        public void TheStateIsChecked()
        {
            // Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.Checked));
            Assert.Fail("Pending: summary.State is Checked");
        }
    }

    [TestFixture]
    public class GivenADocumentCheckedAtTenOClockUtcOnTheFourteenthOfDecember2026 : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                Stored(ContentKey, check, ContentCheckStatus.Pass, contentStamp: Root.ContentStamp, ranAtUtc: new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)));
        }

        [Test]
        [Ignore("Pending")]
        public void CheckedAtUtcIsTheTimeOfTheRun()
        {
            // Assert.That(Summary.CheckedAtUtc, Is.EqualTo(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)));
            Assert.Fail("Pending: summary.CheckedAtUtc is 14-12-2026 10:00 UTC");
        }
    }

    [TestFixture]
    public class GivenADocumentSavedAfterItsLastRun : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument(title: "Home, edited");
            var asChecked = RootSnapshot(ContentKey, title: "Home");
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                Stored(ContentKey, check, ContentCheckStatus.Pass, contentStamp: asChecked.ContentStamp));
        }

        [Test]
        [Ignore("Pending")]
        public void IsStaleIsTrue()
        {
            // Assert.That(Summary.IsStale, Is.True);
            Assert.Fail("Pending: summary.IsStale is true");
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenADocumentNotSavedSinceItsLastRun : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Pass));
        }

        [Test]
        [Ignore("Pending")]
        public void IsStaleIsFalse()
        {
            // Assert.That(Summary.IsStale, Is.False);
            Assert.Fail("Pending: summary.IsStale is false");
        }
    }

    [TestFixture]
    public class GivenStoredResultsWhoseCheckNoLongerResolvesForTheDocument : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var liveCheck = Check(RequirementLevel.Mandatory);
            var removedCheck = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);

            // Only liveCheck still resolves; removedCheck's stored Fail, Pass and NotEvaluated must all vanish.
            Arrange(
                [Target(Root, [], liveCheck)],
                StoredFor(liveCheck, ContentCheckStatus.Pass),
                StoredFor(removedCheck, ContentCheckStatus.Fail, propertyAlias: "title"),
                StoredFor(removedCheck, ContentCheckStatus.Pass, propertyAlias: "summary"),
                StoredFor(removedCheck, ContentCheckStatus.NotEvaluated, propertyAlias: "body"));
        }

        [Test]
        [Ignore("Pending")]
        public void MustFixIsEmpty()
        {
            // Assert.That(Summary.MustFix, Is.Empty);
            Assert.Fail("Pending: summary.MustFix is empty");
        }

        [Test]
        [Ignore("Pending")]
        public void SuggestionsIsEmpty()
        {
            // Assert.That(Summary.Suggestions, Is.Empty);
            Assert.Fail("Pending: summary.Suggestions is empty");
        }

        [Test]
        [Ignore("Pending")]
        public void PassedCountCountsOnlyTheLiveCheck()
        {
            // Assert.That(Summary.PassedCount, Is.EqualTo(1));
            Assert.Fail("Pending: summary.PassedCount is 1");
        }

        [Test]
        [Ignore("Pending")]
        public void NotEvaluatedCountIsZero()
        {
            // Assert.That(Summary.NotEvaluatedCount, Is.EqualTo(0));
            Assert.Fail("Pending: summary.NotEvaluatedCount is 0");
        }

        [Test]
        [Ignore("Pending")]
        public void TotalCountCountsOnlyTheLiveCheck()
        {
            // Assert.That(Summary.TotalCount, Is.EqualTo(1));
            Assert.Fail("Pending: summary.TotalCount is 1");
        }
    }

    [TestFixture]
    public class GivenANotEvaluatedFailClosedCheckThatTheGuardBlocksForThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // The guard resolves Block for the current user at the check's level (stub IGuardResolutionService in T5).
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.NotEvaluated));
        }

        [Test]
        [Ignore("Pending")]
        public void BlocksPublishIsTrue()
        {
            // Assert.That(Summary.BlocksPublish, Is.True);
            Assert.Fail("Pending: summary.BlocksPublish is true");
        }
    }

    [TestFixture]
    public class GivenANotEvaluatedFailClosedCheckAndNoGuardBlocksThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // No guard, or no BlockAt on the matching rule: IGuardResolutionService does not resolve Block.
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.NotEvaluated));
        }

        [Test]
        [Ignore("Pending")]
        public void BlocksPublishIsFalse()
        {
            // Assert.That(Summary.BlocksPublish, Is.False);
            Assert.Fail("Pending: summary.BlocksPublish is false");
        }
    }
}
