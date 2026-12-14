// SUM-3 — Each row reads in plain words
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

// Tab, property and element type names come from content type data (R6). How the builder reads
// it (IContentTypeService or a cache over it) is T6's call, so each scenario below names the
// content type it needs in a comment; T6 adds that stub to the scenario's SetUp.
public class CheckSummaryPlainWordsTests
{
    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenAFailedResultWithAnInstruction : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, name: "Title is required");

            // T2 adds ContentCheckResult.Instruction; set it to "Add a title" on this stored result.
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail));
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowsInstructionIsThatText()
        {
            // Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add a title"));
            Assert.Fail("Pending: the row's instruction is \"Add a title\"");
        }
    }

    [TestFixture]
    public class GivenAFailureOnTheSearchDescriptionOnTheSeoTab : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // Content type: tab alias "seo" named "SEO", holding property "metaDescription" named "Search description".
            NewDocument();
            Root.SetValue("metaDescription", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, propertyAlias: "metaDescription"));
        }

        [Test]
        [Ignore("Pending")]
        public void WhereIsTheTabNameThenThePropertyName()
        {
            // Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "SEO", "Search description" }));
            Assert.Fail("Pending: the row's where is [\"SEO\", \"Search description\"]");
        }
    }

    [TestFixture]
    public class GivenAFailureInsideABlockWhoseFirstShortTextIsPricingQuestions : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // Content type: block list property "faq" on tab "Content"; element type "FAQ item" with short text "question".
            NewDocument();
            var step = Step("faq", index: 1);
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "faqItem")
                .SetValue("question", "Pricing questions")
                .SetValue("answer", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "answer"));
        }

        [Test]
        [Ignore("Pending")]
        public void TheBlockStepOfWhereIsPricingQuestions()
        {
            // Assert.That(Summary.Suggestions.Single().Where, Does.Contain("Pricing questions"));
            Assert.Fail("Pending: the row's where has the block step \"Pricing questions\"");
        }
    }

    [TestFixture]
    public class GivenAFailedResultWithNoTarget : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, propertyAlias: null));
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowIsWholePage()
        {
            // Assert.That(Summary.Suggestions.Single().IsWholePage, Is.True);
            Assert.Fail("Pending: the row's isWholePage is true");
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowHasNoPlaces()
        {
            // Assert.That(Summary.Suggestions.Single().Places, Is.Empty);
            Assert.Fail("Pending: the row's places is empty");
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenAFailedResultWithNoInstructionOnANamedCheck : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended, name: "Quote must name a person");
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail));
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowsInstructionIsTheChecksName()
        {
            // Assert.That(Summary.Suggestions.Single().Instruction, Is.EqualTo("Quote must name a person"));
            Assert.Fail("Pending: the row's instruction is \"Quote must name a person\"");
        }
    }

    [TestFixture]
    public class GivenAFailedResultWithNoInstructionOnAnUnnamedRequiredPropertyCheck : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended, name: null, check: RequiredPropertyCheck());
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail));
        }

        [Test]
        [Ignore("Pending")]
        public void TheRowsInstructionIsTheChecksName()
        {
            // Assert.That(Summary.Suggestions.Single().Instruction, Is.EqualTo("Required property"));
            Assert.Fail("Pending: the row's instruction is \"Required property\"");
        }
    }

    [TestFixture]
    public class GivenABlockWhoseFirstShortTextIsSixtyCharactersLong : SummaryScenario
    {
        private string _longText = null!;

        [SetUp]
        public void SetUp()
        {
            NewDocument();
            _longText = new string('a', 30) + new string('b', 30);
            var step = Step("faq", index: 1);
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "faqItem")
                .SetValue("question", _longText)
                .SetValue("answer", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "answer"));
        }

        [Test]
        [Ignore("Pending")]
        public void ItsFallbackLabelIsTheFirstFortyCharactersThenAnEllipsis()
        {
            // Assert.That(Summary.Suggestions.Single().Places.Single().Path.Single().FallbackLabel, Is.EqualTo(_longText[..40] + "…"));
            Assert.Fail("Pending: the block step's fallbackLabel is the first 40 characters followed by \"…\"");
        }
    }

    [TestFixture]
    public class GivenTheThirdTestimonialBlockWithNoShortTextValues : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            // Content type: element type alias "testimonial" named "Testimonial".
            NewDocument();
            var step = Step("testimonials", index: 3);
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "testimonial").SetValue("quote", null);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "quote"));
        }

        [Test]
        [Ignore("Pending")]
        public void ItsFallbackLabelIsTestimonialThree()
        {
            // Assert.That(Summary.Suggestions.Single().Places.Single().Path.Single().FallbackLabel, Is.EqualTo("Testimonial 3"));
            Assert.Fail("Pending: the block step's fallbackLabel is \"Testimonial 3\"");
        }
    }
}
