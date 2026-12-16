// SUM-1 — The summary knows the page's state
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Summary;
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
        public void TheStateIsNoChecks()
        {
            Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.NoChecks));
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
        public void TheStateIsNeverChecked()
        {
            Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.NeverChecked));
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
        public void TheStateIsChecked()
        {
            Assert.That(Summary.State, Is.EqualTo(CheckSummaryState.Checked));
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
                Stored(ContentKey, check, ContentCheckStatus.Pass, contentStamp: CurrentStamp, ranAtUtc: new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)));
        }

        [Test]
        public void CheckedAtUtcIsTheTimeOfTheRun()
        {
            Assert.That(Summary.CheckedAtUtc, Is.EqualTo(new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc)));
        }
    }

    [TestFixture]
    public class GivenADocumentSavedAfterItsLastRun : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                Stored(ContentKey, check, ContentCheckStatus.Pass, contentStamp: "a stamp from before the last save"));
        }

        [Test]
        public void IsStaleIsTrue()
        {
            Assert.That(Summary.IsStale, Is.True);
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
        public void IsStaleIsFalse()
        {
            Assert.That(Summary.IsStale, Is.False);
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
        public void MustFixIsEmpty()
        {
            Assert.That(Summary.MustFix, Is.Empty);
        }

        [Test]
        public void SuggestionsIsEmpty()
        {
            Assert.That(Summary.Suggestions, Is.Empty);
        }

        [Test]
        public void PassedCountCountsOnlyTheLiveCheck()
        {
            Assert.That(Summary.PassedCount, Is.EqualTo(1));
        }

        [Test]
        public void NotEvaluatedCountIsZero()
        {
            Assert.That(Summary.NotEvaluatedCount, Is.EqualTo(0));
        }

        [Test]
        public void TotalCountCountsOnlyTheLiveCheck()
        {
            Assert.That(Summary.TotalCount, Is.EqualTo(1));
        }
    }

    [TestFixture]
    public class GivenANotEvaluatedFailClosedCheckThatTheGuardBlocksForThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // The guard resolves Block for the current user at the check's level.
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.NotEvaluated));
        }

        [Test]
        public void BlocksPublishIsTrue()
        {
            Assert.That(Summary.BlocksPublish, Is.True);
        }
    }

    [TestFixture]
    public class GivenANotEvaluatedFailClosedCheckAndNoGuardBlocksThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // No guard, or no BlockAt on the matching rule: IGuardResolutionService resolves Warn, the default stub.
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.NotEvaluated));
        }

        [Test]
        public void BlocksPublishIsFalse()
        {
            Assert.That(Summary.BlocksPublish, Is.False);
        }
    }

    [TestFixture]
    public class GivenAFailClosedCheckThatNeverRanAndTheGuardBlocksForThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)]);
        }

        [Test]
        public void BlocksPublishIsTrue()
        {
            Assert.That(Summary.BlocksPublish, Is.True);
        }
    }

    [TestFixture]
    public class GivenAFailedFailClosedCheckAndTheGuardBlocksForThisUser : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail));
        }

        [Test]
        public void BlocksPublishIsFalseBecauseARealFailureIsNotAMissedCheck()
        {
            Assert.That(Summary.BlocksPublish, Is.False);
        }
    }

    [TestFixture]
    public class GivenOnlyBlockChecksResolveAndTheirResultIsFresh : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // No policy sits on the document itself, so no target has an empty Path.
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            var (target, stored) = FailingBlock(check, "blocks", "quote", 1);
            GuardResolves(ContentCheckResponse.Block);
            Arrange([target], stored);
        }

        [Test]
        public void IsStaleIsFalse()
        {
            Assert.That(Summary.IsStale, Is.False);
        }

        [Test]
        public void BlocksPublishIsFalse()
        {
            Assert.That(Summary.BlocksPublish, Is.False);
        }
    }

    [TestFixture]
    public class GivenAFailClosedCheckSkippedBecauseABlockingCheckFailedAndTheGuardBlocks : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange(
                [Target(Root, [], check)],
                StoredFor(check, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited));
        }

        [Test]
        public void BlocksPublishIsTrue()
        {
            Assert.That(Summary.BlocksPublish, Is.True);
        }

        [Test]
        public void TheSkippedChecksAreTheCause()
        {
            Assert.That(Summary.BlocksPublishFromSkipped, Is.True);
        }

        [Test]
        public void TheCouldntBeCheckedChecksAreNotTheCause()
        {
            Assert.That(Summary.BlocksPublishFromNotEvaluated, Is.False);
        }
    }

    [TestFixture]
    public class GivenAFailClosedCheckThatErroredAndTheGuardBlocks : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange(
                [Target(Root, [], check)],
                StoredFor(check, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.Error));
        }

        [Test]
        public void TheCouldntBeCheckedChecksAreTheCause()
        {
            Assert.That(Summary.BlocksPublishFromNotEvaluated, Is.True);
        }

        [Test]
        public void TheSkippedChecksAreNotTheCause()
        {
            Assert.That(Summary.BlocksPublishFromSkipped, Is.False);
        }
    }

    [TestFixture]
    public class GivenBothASkippedAndAnErroredFailClosedCheckAndTheGuardBlocks : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            GuardResolves(ContentCheckResponse.Block);
            var skipped = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            var errored = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange(
                [Target(Root, [], skipped, errored)],
                StoredFor(skipped, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited),
                StoredFor(errored, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.Error));
        }

        [Test]
        public void BothAreCauses()
        {
            Assert.Multiple(() =>
            {
                Assert.That(Summary.BlocksPublishFromSkipped, Is.True);
                Assert.That(Summary.BlocksPublishFromNotEvaluated, Is.True);
            });
        }
    }
}
