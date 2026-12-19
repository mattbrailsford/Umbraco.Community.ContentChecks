// SUM-3 — Each row reads in plain words
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

// Tab, property and element type names come from content type data (R6), read through
// IContentTypeService; each scenario that needs a name stubs the content type it reads.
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

            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, instruction: "Add a title"));
        }

        [Test]
        public void TheRowsInstructionIsThatText()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add a title"));
        }
    }

    [TestFixture]
    public class GivenAFailedResultWithGuidance : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Recommended);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, guidance: "The tone should be friendly."));
        }

        [Test]
        public void TheRowsGuidanceIsThatText()
        {
            Assert.That(Summary.Suggestions.Single().Guidance, Is.EqualTo("The tone should be friendly."));
        }
    }

    [TestFixture]
    public class GivenAFailureOnTheSearchDescriptionOnTheSeoTab : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            RootType(NamedContentType(
                "Page",
                [NamedPropertyType("metaDescription", "Search description")],
                ("seo", "SEO", ["metaDescription"])));
            Root.SetValue("metaDescription", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, propertyAlias: "metaDescription"));
        }

        [Test]
        public void WhereIsTheTabNameThenThePropertyName()
        {
            Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "SEO", "Search description" }));
        }
    }

    [TestFixture]
    public class GivenAFailureInsideABlockWhoseFirstShortTextIsPricingQuestions : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var dataTypeKey = Guid.NewGuid();
            var faqProperty = NamedPropertyType("faq", "FAQ", "Umbraco.BlockList", dataTypeKey);
            RootType(NamedContentType("Page", [faqProperty], ("content", "Content", ["faq"])));
            var faqItem = NamedContentType(
                "FAQ item",
                [NamedPropertyType("question", "Question"), NamedPropertyType("answer", "Answer")]);
            ElementType(faqItem);
            BlockConfiguration(dataTypeKey, (faqItem.Object.Key, "{{question}}"));

            var step = Step("faq", index: 1);
            DocumentProperty(faqProperty, "raw:faq");
            BlockValue("raw:faq", Instance(faqItem, step.ElementKey, ("question", "Pricing questions", "Umbraco.TextBox"), ("answer", string.Empty, "Umbraco.TextBox")));
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "faqItem")
                .SetValue("question", "Pricing questions")
                .SetValue("answer", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "answer"));
        }

        [Test]
        public void TheBlockStepOfWhereIsPricingQuestions()
        {
            Assert.That(Summary.Suggestions.Single().Where, Does.Contain("Pricing questions"));
        }

        [Test]
        public void WhereEndsAtTheBlockWithoutThePropertyInsideIt()
        {
            Assert.That(Summary.Suggestions.Single().Where, Is.EqualTo(new[] { "Content", "FAQ", "Pricing questions" }));
        }

        [Test]
        public void TheBlockStepsLabelTemplateIsTheOneInTheBlockConfiguration()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().Path.Single().LabelTemplate, Is.EqualTo("{{question}}"));
        }
    }

    [TestFixture]
    public class GivenAFailureInsideABlockInsideABlockWhereOnlyTheInnerBlockHasAPolicy : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var sectionsProperty = NamedPropertyType("sections", "Sections", "Umbraco.BlockList");
            RootType(NamedContentType("Page", [sectionsProperty], ("content", "Content", ["sections"])));
            var cardsProperty = NamedPropertyType("cards", "Cards", "Umbraco.BlockList");
            var section = NamedContentType("Section", [NamedPropertyType("heading", "Heading"), cardsProperty]);
            var card = NamedContentType("Card", [NamedPropertyType("title", "Title"), NamedPropertyType("text", "Text")]);
            ElementType(section);
            ElementType(card);

            var outer = Step("sections", index: 1);
            var inner = Step("cards", index: 2);
            DocumentProperty(sectionsProperty, "raw:sections");
            BlockValue("raw:sections", Instance(section, outer.ElementKey, ("cards", "raw:cards", "Umbraco.BlockList")));
            BlockValue("raw:cards", Instance(card, inner.ElementKey));

            // Only the inner block's type has a policy, so only it resolves as a target.
            var block = new InMemoryContentCheckSnapshot(inner.ElementKey, "card").SetValue("text", null);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [outer, inner], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [outer, inner], propertyAlias: "text"));
        }

        [Test]
        public void TheOuterBlocksFallbackLabelIsItsElementTypeName()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().Path[0].FallbackLabel, Is.EqualTo("Section"));
        }

        [Test]
        public void WhereUsesNamesForEveryStep()
        {
            Assert.That(
                Summary.Suggestions.Single().Where,
                Is.EqualTo(new[] { "Content", "Sections", "Section", "Cards", "Card" }));
        }

        [Test]
        public void ThePlaceNamesTheFieldInsideTheBlockByItsPropertyName()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().FieldName, Is.EqualTo("Text"));
        }

        [Test]
        public void ThePlaceNamesItsTab()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().TabName, Is.EqualTo("Content"));
        }

        [Test]
        public void EachBlockStepNamesItsBlockProperty()
        {
            Assert.That(
                Summary.Suggestions.Single().Places.Single().Path.Select(step => step.PropertyName),
                Is.EqualTo(new[] { "Sections", "Cards" }));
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
        public void TheRowIsWholePage()
        {
            Assert.That(Summary.Suggestions.Single().IsWholePage, Is.True);
        }

        [Test]
        public void TheRowHasNoPlaces()
        {
            Assert.That(Summary.Suggestions.Single().Places, Is.Empty);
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
        public void TheRowsInstructionIsTheChecksName()
        {
            Assert.That(Summary.Suggestions.Single().Instruction, Is.EqualTo("Quote must name a person"));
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
        public void TheRowsInstructionIsTheChecksName()
        {
            Assert.That(Summary.Suggestions.Single().Instruction, Is.EqualTo("Required property"));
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
            var faqProperty = NamedPropertyType("faq", "FAQ", "Umbraco.BlockList");
            RootType(NamedContentType("Page", [faqProperty]));
            var faqItem = NamedContentType(
                "FAQ item",
                [NamedPropertyType("question", "Question"), NamedPropertyType("answer", "Answer")]);
            ElementType(faqItem);
            _longText = new string('a', 30) + new string('b', 30);
            var step = Step("faq", index: 1);
            DocumentProperty(faqProperty, "raw:faq");
            BlockValue("raw:faq", Instance(faqItem, step.ElementKey, ("question", _longText, "Umbraco.TextBox")));
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "faqItem")
                .SetValue("question", _longText)
                .SetValue("answer", string.Empty);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "answer"));
        }

        [Test]
        public void ItsFallbackLabelIsTheFirstFortyCharactersThenAnEllipsis()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().Path.Single().FallbackLabel, Is.EqualTo(_longText[..40] + "…"));
        }
    }

    [TestFixture]
    public class GivenTheThirdTestimonialBlockWithNoShortTextValues : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var testimonialsProperty = NamedPropertyType("testimonials", "Testimonials", "Umbraco.BlockList");
            RootType(NamedContentType("Page", [testimonialsProperty]));
            var testimonial = NamedContentType("Testimonial", [NamedPropertyType("quote", "Quote")]);
            ElementType(testimonial);
            var step = Step("testimonials", index: 3);
            DocumentProperty(testimonialsProperty, "raw:testimonials");
            BlockValue("raw:testimonials", Instance(testimonial, step.ElementKey, ("quote", null, "Umbraco.TextBox")));
            var block = new InMemoryContentCheckSnapshot(step.ElementKey, "testimonial").SetValue("quote", null);
            var check = Check(RequirementLevel.Recommended);
            Arrange(
                [Target(Root, []), Target(block, [step], check)],
                StoredFor(check, ContentCheckStatus.Fail, path: [step], propertyAlias: "quote"));
        }

        [Test]
        public void ItsFallbackLabelIsTheElementTypeName()
        {
            Assert.That(Summary.Suggestions.Single().Places.Single().Path.Single().FallbackLabel, Is.EqualTo("Testimonial"));
        }
    }
}
