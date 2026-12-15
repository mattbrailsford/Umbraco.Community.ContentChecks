// SUM-4 — The same problem shows once, in page order
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

// As in CheckSummaryPlainWordsTests, content type names and tab order are stubbed per scenario.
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
        public void SuggestionsHasOneRow()
        {
            Assert.That(Summary.Suggestions, Has.Count.EqualTo(1));
        }

        [Test]
        public void TheRowHasThreePlaces()
        {
            Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(3));
        }

        [Test]
        public void TheRowsKeyEqualsTheCheckKey()
        {
            Assert.That(Summary.Suggestions.Single().Key, Is.EqualTo(_check.CheckKey.ToString()));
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
        public void MustFixHasOneRow()
        {
            Assert.That(Summary.MustFix, Has.Count.EqualTo(1));
        }

        [Test]
        public void TheRowHasTwoPlaces()
        {
            Assert.That(Summary.MustFix.Single().Places, Has.Count.EqualTo(2));
        }
    }

    [TestFixture]
    public class GivenAMergedRowWhosePlacesAreQuoteOneAndQuoteTwoUnderContentTestimonials : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            RootType(NamedContentType(
                "Page",
                [NamedPropertyType("testimonials", "Testimonials", "Umbraco.BlockList")],
                ("content", "Content", ["testimonials"])));
            var check = Check(RequirementLevel.Recommended);
            var first = FailingBlock(check, "testimonials", "testimonial", 1, label: "Quote 1");
            var second = FailingBlock(check, "testimonials", "testimonial", 2, label: "Quote 2");
            Arrange([Target(Root, []), first.Target, second.Target], first.Stored, second.Stored);
        }

        [Test]
        public void WhereIsTheSharedPart()
        {
            Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "Content", "Testimonials" }));
        }
    }

    [TestFixture]
    public class GivenAMergedRowWhosePlacesAreInTwoDifferentBlockPropertiesWithTheSameName : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            RootType(NamedContentType(
                "Page",
                [
                    NamedPropertyType("cardsA", "Cards", "Umbraco.BlockList"),
                    NamedPropertyType("cardsB", "Cards", "Umbraco.BlockList"),
                ],
                ("content", "Content", ["cardsA", "cardsB"])));
            var check = Check(RequirementLevel.Recommended);
            var first = FailingBlock(check, "cardsA", "card", 1, label: "Card");
            var second = FailingBlock(check, "cardsB", "card", 1, label: "Card");
            Arrange([Target(Root, []), first.Target, second.Target], first.Stored, second.Stored);
        }

        [Test]
        public void WhereStopsBeforeThePropertyNameBecauseTheyAreNotTheSameProperty()
        {
            Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "Content" }));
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
        public void TheFirstPlacesAdviceIsItsOwnText()
        {
            Assert.That(Summary.Suggestions.Single().Places[0].Advice, Is.EqualTo("Say who gave this quote."));
        }

        [Test]
        public void TheSecondPlacesAdviceIsItsOwnText()
        {
            Assert.That(Summary.Suggestions.Single().Places[1].Advice, Is.EqualTo("Add the customer's job title."));
        }
    }

    [TestFixture]
    public class GivenFailuresOnAPropertyOnTheSecondTabAndOnAPropertyOnTheFirstTab : SummaryScenario
    {
        private ResolvedContentCheck _firstTabCheck = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            RootType(NamedContentType(
                "Page",
                [NamedPropertyType("title", "Title"), NamedPropertyType("metaDescription", "Search description")],
                ("content", "Content", ["title"]),
                ("seo", "SEO", ["metaDescription"])));
            _firstTabCheck = Check(RequirementLevel.Recommended);
            var secondTabCheck = Check(RequirementLevel.Recommended);

            // The second tab's failure is stored first, so stored order alone would get this wrong.
            Arrange(
                [Target(Root, [], _firstTabCheck, secondTabCheck)],
                StoredFor(secondTabCheck, ContentCheckStatus.Fail, propertyAlias: "metaDescription"),
                StoredFor(_firstTabCheck, ContentCheckStatus.Fail, propertyAlias: "title"));
        }

        [Test]
        public void TheFirstTabsRowComesFirst()
        {
            Assert.That(Summary.Suggestions[0].CheckKey, Is.EqualTo(_firstTabCheck.CheckKey));
        }
    }

    [TestFixture]
    public class GivenAnOptionalFailureOnAnEarlierTabAndARecommendedFailureOnALaterTab : SummaryScenario
    {
        private ResolvedContentCheck _recommended = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            RootType(NamedContentType(
                "Page",
                [NamedPropertyType("title", "Title"), NamedPropertyType("metaDescription", "Search description")],
                ("content", "Content", ["title"]),
                ("seo", "SEO", ["metaDescription"])));
            var optional = Check(RequirementLevel.Optional);
            _recommended = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, [], optional, _recommended)],
                StoredFor(optional, ContentCheckStatus.Fail, propertyAlias: "title"),
                StoredFor(_recommended, ContentCheckStatus.Fail, propertyAlias: "metaDescription"));
        }

        [Test]
        public void TheRecommendedRowComesFirstDespiteBeingOnALaterTab()
        {
            Assert.That(Summary.Suggestions[0].CheckKey, Is.EqualTo(_recommended.CheckKey));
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
        public void TheWholePageRowIsLast()
        {
            Assert.That(Summary.Suggestions[^1].CheckKey, Is.EqualTo(_wholePageCheck.CheckKey));
        }
    }

    [TestFixture]
    public class GivenAMergedRowWithPlacesInBlocksFiveTwoAndNine : SummaryScenario
    {
        private Dictionary<int, Guid> _keysByIndex = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended);
            var blocks = new[] { 5, 2, 9 }
                .Select(i => (Index: i, Block: FailingBlock(check, "testimonials", "testimonial", i)))
                .ToList();
            _keysByIndex = blocks.ToDictionary(b => b.Index, b => b.Block.Target.Path[0].ElementKey);
            Arrange([Target(Root, []), .. blocks.Select(b => b.Block.Target)], [.. blocks.Select(b => b.Block.Stored)]);
        }

        [Test]
        public void ThePlacesAreInPageOrder()
        {
            var keysByIndex = _keysByIndex;
            Assert.That(
                Summary.Suggestions.Single().Places.Select(p => p.Path.Single().ElementKey),
                Is.EqualTo(new[] { keysByIndex[2], keysByIndex[5], keysByIndex[9] }));
        }
    }
}
