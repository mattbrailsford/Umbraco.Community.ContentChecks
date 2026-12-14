// SUM-4 — The same problem shows once, in page order
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

// As in CheckSummaryPlainWordsTests, content type names and tab order are named in a comment per
// scenario; T6/T7 add that stub to the scenario's SetUp.
public class CheckSummaryMergeAndOrderTests
{
    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenTheSameRecommendedCheckFailingInThreeTestimonialBlocks : SummaryScenario
    {
        private ResolvedContentCheck _check = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _check = Check(RequirementLevel.Recommended, name: "Quote must name a person");
            var blocks = new[] { 1, 2, 3 }
                .Select(i => FailingBlock(_check, "testimonials", "testimonial", i))
                .ToList();
            Arrange([Target(Root, []), .. blocks.Select(b => b.Target)], [.. blocks.Select(b => b.Stored)]);
        }

        [Test]
        [Ignore("Pending")]
        public void SuggestionsHasOneRow()
        {
            // Assert.That(Summary.Suggestions, Has.Count.EqualTo(1));
            Assert.Fail("Pending: summary.Suggestions has 1 row");
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowHasThreePlaces()
        {
            // Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(3));
            Assert.Fail("Pending: the row has 3 places");
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowsKeyEqualsTheCheckKey()
        {
            // Assert.That(Summary.Suggestions.Single().Key, Is.EqualTo(_check.CheckKey.ToString()));
            Assert.Fail("Pending: the row's Key equals the check key");
        }
    }

    [TestFixture]
    public class GivenTheSameMandatoryCheckFailingInTwoFeatureCards : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, name: "Feature card needs a heading");
            var blocks = new[] { 1, 2 }
                .Select(i => FailingBlock(check, "features", "featureCard", i))
                .ToList();
            Arrange([Target(Root, []), .. blocks.Select(b => b.Target)], [.. blocks.Select(b => b.Stored)]);
        }

        [Test]
        [Ignore("Pending")]
        public void MustFixHasOneRow()
        {
            // Assert.That(Summary.MustFix, Has.Count.EqualTo(1));
            Assert.Fail("Pending: summary.MustFix has 1 row");
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowHasTwoPlaces()
        {
            // Assert.That(Summary.MustFix.Single().Places, Has.Count.EqualTo(2));
            Assert.Fail("Pending: the row has 2 places");
        }
    }

    [TestFixture]
    public class GivenAMergedRowWhosePlacesAreQuoteOneAndQuoteTwoUnderContentTestimonials : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // Content type: property "testimonials" named "Testimonials" on tab "Content".
            NewDocument();
            var check = Check(RequirementLevel.Recommended);
            var first = FailingBlock(check, "testimonials", "testimonial", 1, label: "Quote 1");
            var second = FailingBlock(check, "testimonials", "testimonial", 2, label: "Quote 2");
            Arrange([Target(Root, []), first.Target, second.Target], first.Stored, second.Stored);
        }

        [Test]
        [Ignore("Pending")]
        public void WhereIsTheSharedPart()
        {
            // Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "Content", "Testimonials" }));
            Assert.Fail("Pending: the merged row's where is [\"Content\", \"Testimonials\"]");
        }
    }

    [TestFixture]
    public class GivenAMergedRowWhosePlacesHaveDifferentRubricMessages : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended, name: "Quote must name a person");
            var first = FailingBlock(check, "testimonials", "testimonial", 1, message: "Say who gave this quote.");
            var second = FailingBlock(check, "testimonials", "testimonial", 2, message: "Add the customer's job title.");
            Arrange([Target(Root, []), first.Target, second.Target], first.Stored, second.Stored);
        }

        [Test]
        [Ignore("Pending")]
        public void TheFirstPlacesAdviceIsItsOwnText()
        {
            // Assert.That(Summary.Suggestions.Single().Places[0].Advice, Is.EqualTo("Say who gave this quote."));
            Assert.Fail("Pending: place 1's advice is \"Say who gave this quote.\"");
        }

        [Test]
        [Ignore("Pending")]
        public void TheSecondPlacesAdviceIsItsOwnText()
        {
            // Assert.That(Summary.Suggestions.Single().Places[1].Advice, Is.EqualTo("Add the customer's job title."));
            Assert.Fail("Pending: place 2's advice is \"Add the customer's job title.\"");
        }
    }

    [TestFixture]
    public class GivenFailuresOnAPropertyOnTheSecondTabAndOnAPropertyOnTheFirstTab : SummaryScenario
    {
        private ResolvedContentCheck _firstTabCheck = null!;

        [SetUp]
        public void SetUp()
        {
            // Content type: tab "Content" (first) holds "title"; tab "SEO" (second) holds "metaDescription".
            NewDocument();
            _firstTabCheck = Check(RequirementLevel.Recommended);
            var secondTabCheck = Check(RequirementLevel.Recommended);

            // The second tab's failure is stored first, so stored order alone would get this wrong.
            Arrange(
                [Target(Root, [], _firstTabCheck, secondTabCheck)],
                StoredFor(secondTabCheck, ContentCheckStatus.Fail, propertyAlias: "metaDescription"),
                StoredFor(_firstTabCheck, ContentCheckStatus.Fail, propertyAlias: "title"));
        }

        [Test]
        [Ignore("Pending")]
        public void TheFirstTabsRowComesFirst()
        {
            // Assert.That(Summary.Suggestions[0].CheckKey, Is.EqualTo(_firstTabCheck.CheckKey));
            Assert.Fail("Pending: summary.Suggestions[0] is the first tab's row");
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenAWholePageFailureAndAPropertyFailureInTheSameList : SummaryScenario
    {
        private ResolvedContentCheck _wholePageCheck = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _wholePageCheck = Check(RequirementLevel.Recommended);
            var propertyCheck = Check(RequirementLevel.Recommended);

            // The whole-page failure is stored first, so stored order alone would get this wrong.
            Arrange(
                [Target(Root, [], _wholePageCheck, propertyCheck)],
                StoredFor(_wholePageCheck, ContentCheckStatus.Fail, propertyAlias: null),
                StoredFor(propertyCheck, ContentCheckStatus.Fail, propertyAlias: "title"));
        }

        [Test]
        [Ignore("Pending")]
        public void TheWholePageRowIsLast()
        {
            // Assert.That(Summary.Suggestions[^1].CheckKey, Is.EqualTo(_wholePageCheck.CheckKey));
            Assert.Fail("Pending: the last row in summary.Suggestions is the whole-page row");
        }
    }

    [TestFixture]
    public class GivenAMergedRowWithPlacesInBlocksFiveTwoAndNine : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended);
            var blocks = new[] { 5, 2, 9 }
                .Select(i => FailingBlock(check, "testimonials", "testimonial", i))
                .ToList();
            Arrange([Target(Root, []), .. blocks.Select(b => b.Target)], [.. blocks.Select(b => b.Stored)]);
        }

        [Test]
        [Ignore("Pending")]
        public void ThePlacesAreInPageOrder()
        {
            // Assert.That(Summary.Suggestions.Single().Places.Select(p => p.Path.Single().Index), Is.EqualTo(new[] { 2, 5, 9 }));
            Assert.Fail("Pending: the row's places are in block order 2, 5, 9");
        }
    }
}
