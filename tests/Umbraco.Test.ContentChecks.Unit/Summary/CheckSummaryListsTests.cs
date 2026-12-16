// SUM-2 — Failures are split into Must fix and Suggestions
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Summary;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

public class CheckSummaryListsTests
{
    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenAFailedResultOnAMandatoryCheck : SummaryScenario
    {
        private ResolvedContentCheck _check = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _check = Check(RequirementLevel.Mandatory);
            Arrange([Target(Root, [], _check)], StoredFor(_check, ContentCheckStatus.Fail));
        }

        [Test]
        public void ItIsInMustFix()
        {
            Assert.That(Summary.MustFix.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
        }
    }

    [TestFixture]
    public class GivenAFailedResultOnARecommendedCheck : SummaryScenario
    {
        private ResolvedContentCheck _check = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _check = Check(RequirementLevel.Recommended);
            Arrange([Target(Root, [], _check)], StoredFor(_check, ContentCheckStatus.Fail));
        }

        [Test]
        public void ItIsInSuggestions()
        {
            Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
        }
    }

    [TestFixture]
    public class GivenAFailedOptionalResultAndAFailedRecommendedResult : SummaryScenario
    {
        private ResolvedContentCheck _optional = null!;
        private ResolvedContentCheck _recommended = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _optional = Check(RequirementLevel.Optional);
            _recommended = Check(RequirementLevel.Recommended);

            // Optional is stored first, so a list that only kept stored order would put it first.
            Arrange(
                [Target(Root, [], _optional, _recommended)],
                StoredFor(_optional, ContentCheckStatus.Fail),
                StoredFor(_recommended, ContentCheckStatus.Fail));
        }

        [Test]
        public void SuggestionsListsTheRecommendedOneFirst()
        {
            Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _recommended.CheckKey, _optional.CheckKey }));
        }
    }

    [TestFixture]
    public class GivenAWarnResultOnAMandatoryCheck : SummaryScenario
    {
        private ResolvedContentCheck _check = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _check = Check(RequirementLevel.Mandatory);
            Arrange([Target(Root, [], _check)], StoredFor(_check, ContentCheckStatus.Warn));
        }

        [Test]
        public void ItIsInSuggestionsNotMustFix()
        {
            Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
        }
    }

    [TestFixture]
    public class GivenThreePassResultsAndOneNotApplicableResult : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            ResolvedContentCheck[] checks = [Check(), Check(), Check(), Check()];
            Arrange(
                [Target(Root, [], checks)],
                StoredFor(checks[0], ContentCheckStatus.Pass, propertyAlias: "title"),
                StoredFor(checks[1], ContentCheckStatus.Pass, propertyAlias: "summary"),
                StoredFor(checks[2], ContentCheckStatus.Pass, propertyAlias: "body"),
                StoredFor(checks[3], ContentCheckStatus.NotApplicable, propertyAlias: "metaDescription"));
        }

        [Test]
        public void PassedCountIsFour()
        {
            Assert.That(Summary.PassedCount, Is.EqualTo(4));
        }
    }

    [TestFixture]
    public class GivenSkippedResultsOfMixedLevels : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var mandatory = Check(RequirementLevel.Mandatory);
            var recommended = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, [], mandatory, recommended)],
                StoredFor(mandatory, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited),
                StoredFor(recommended, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited));
        }

        [Test]
        public void SkippedCountIsTwo()
        {
            Assert.That(Summary.SkippedCount, Is.EqualTo(2));
        }

        [Test]
        public void SkippedMandatoryCountIsOne()
        {
            Assert.That(Summary.SkippedMandatoryCount, Is.EqualTo(1));
        }
    }

    [TestFixture]
    public class GivenAMandatoryCheckThatErroredRatherThanSkipped : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var errored = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], errored)],
                StoredFor(errored, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.Error));
        }

        [Test]
        public void SkippedMandatoryCountIsZero()
        {
            Assert.That(Summary.SkippedMandatoryCount, Is.EqualTo(0));
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenAResultSkippedBecauseABlockingCheckFailed : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var skipped = Check(RequirementLevel.Recommended);
            var errored = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, [], skipped, errored)],
                StoredFor(skipped, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited),
                StoredFor(errored, ContentCheckStatus.NotEvaluated, notEvaluatedReason: ContentCheckNotEvaluatedReason.Error));
        }

        [Test]
        public void SkippedCountIsOne()
        {
            Assert.That(Summary.SkippedCount, Is.EqualTo(1));
        }

        [Test]
        public void ItIsNotCountedAsNotEvaluated()
        {
            Assert.That(Summary.NotEvaluatedCount, Is.EqualTo(1));
        }
    }

    [TestFixture]
    public class GivenANotEvaluatedResultOnAMandatoryCheckSetToFailClosed : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, notEvaluatedPolicy: ContentCheckNotEvaluatedPolicy.FailClosed);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.NotEvaluated));
        }

        [Test]
        public void NotEvaluatedCountIsOne()
        {
            Assert.That(Summary.NotEvaluatedCount, Is.EqualTo(1));
        }

        [Test]
        public void ItIsNotInMustFix()
        {
            Assert.That(Summary.MustFix, Is.Empty);
        }

        [Test]
        public void ItIsNotInSuggestions()
        {
            Assert.That(Summary.Suggestions, Is.Empty);
        }
    }

    [TestFixture]
    public class GivenAStoredFailureOnACheckThatChangedFromRecommendedToMandatory : SummaryScenario
    {
        private ResolvedContentCheck _liveCheck = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var asRun = Check(RequirementLevel.Recommended);

            // Same check, edited since the run: the live resolution now says Mandatory.
            _liveCheck = new ResolvedContentCheck
            {
                CheckKey = asRun.CheckKey,
                CheckType = asRun.CheckType,
                Config = asRun.Config,
                RequirementLevel = RequirementLevel.Mandatory,
            };
            Arrange([Target(Root, [], _liveCheck)], StoredFor(asRun, ContentCheckStatus.Fail));
        }

        [Test]
        public void ItIsInMustFix()
        {
            Assert.That(Summary.MustFix.Select(i => i.CheckKey), Is.EqualTo(new[] { _liveCheck.CheckKey }));
        }
    }

    [TestFixture]
    public class GivenAFailedCheckThatResolvesAsRecommendedAndAsMandatoryThroughTwoPolicies : SummaryScenario
    {
        private ResolvedContentCheck _check = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _check = Check(RequirementLevel.Recommended);
            var asMandatory = new ResolvedContentCheck
            {
                CheckKey = _check.CheckKey,
                CheckType = _check.CheckType,
                Config = _check.Config,
                RequirementLevel = RequirementLevel.Mandatory,
            };
            Arrange([Target(Root, [], _check, asMandatory)], StoredFor(_check, ContentCheckStatus.Fail));
        }

        [Test]
        public void ItIsInMustFix()
        {
            Assert.That(Summary.MustFix.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
        }
    }
}
