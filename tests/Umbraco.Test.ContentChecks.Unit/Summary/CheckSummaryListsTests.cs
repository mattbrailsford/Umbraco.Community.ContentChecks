// SUM-2 — Failures are split into Must fix and Suggestions
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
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
        [Ignore("Pending")]
        public void ItIsInMustFix()
        {
            // Assert.That(Summary.MustFix.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
            Assert.Fail("Pending: summary.MustFix holds exactly the Mandatory check's row");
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
        [Ignore("Pending")]
        public void ItIsInSuggestions()
        {
            // Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
            Assert.Fail("Pending: summary.Suggestions holds exactly the Recommended check's row");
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
        [Ignore("Pending")]
        public void SuggestionsListsTheRecommendedOneFirst()
        {
            // Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _recommended.CheckKey, _optional.CheckKey }));
            Assert.Fail("Pending: summary.Suggestions is [recommended row, optional row]");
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
        [Ignore("Pending")]
        public void ItIsInSuggestionsNotMustFix()
        {
            // Assert.That(Summary.Suggestions.Select(i => i.CheckKey), Is.EqualTo(new[] { _check.CheckKey }));
            Assert.Fail("Pending: summary.Suggestions holds exactly the Warn result's row");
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
        [Ignore("Pending")]
        public void PassedCountIsFour()
        {
            // Assert.That(Summary.PassedCount, Is.EqualTo(4));
            Assert.Fail("Pending: summary.PassedCount is 4");
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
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
        [Ignore("Pending")]
        public void NotEvaluatedCountIsOne()
        {
            // Assert.That(Summary.NotEvaluatedCount, Is.EqualTo(1));
            Assert.Fail("Pending: summary.NotEvaluatedCount is 1");
        }

        [Test]
        [Ignore("Pending")]
        public void ItIsNotInMustFix()
        {
            // Assert.That(Summary.MustFix, Is.Empty);
            Assert.Fail("Pending: summary.MustFix is empty");
        }

        [Test]
        [Ignore("Pending")]
        public void ItIsNotInSuggestions()
        {
            // Assert.That(Summary.Suggestions, Is.Empty);
            Assert.Fail("Pending: summary.Suggestions is empty");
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
        [Ignore("Pending")]
        public void ItIsInMustFix()
        {
            // Assert.That(Summary.MustFix.Select(i => i.CheckKey), Is.EqualTo(new[] { _liveCheck.CheckKey }));
            Assert.Fail("Pending: summary.MustFix holds the check's row at its live Mandatory level");
        }
    }
}
