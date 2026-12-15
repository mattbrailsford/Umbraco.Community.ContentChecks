// VIEW-2 — Row text reads like a sentence an editor would say
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

public class CheckSummaryRowWordingTests
{
    /// <summary>
    /// A "cards" block property holding one block per given element type (named by the caller), each
    /// failing the given check on its "icon" field.
    /// </summary>
    public abstract class BlocksScenario : SummaryScenario
    {
        protected void ArrangeBlocks(IContentCheck? checkType, params Mock<IContentType>[] elementTypes)
            => ArrangeBlocksWithInstruction(checkType, "Add an icon", elementTypes);

        protected void ArrangeBlocksWithInstruction(IContentCheck? checkType, string? instruction, params Mock<IContentType>[] elementTypes)
        {
            NewDocument();
            var cards = NamedPropertyType("cards", "Cards", "Umbraco.BlockList");
            RootType(NamedContentType("Page", [cards], ("content", "Content", ["cards"])));
            var steps = new List<ContentCheckLocationStep>();
            var instances = new List<Core.Policies.Elements.ContentCheckElementInstance>();
            foreach (var (type, i) in elementTypes.Select((t, i) => (t, i)))
            {
                ElementType(type);
                var step = Step("cards", index: i + 1);
                steps.Add(step);
                instances.Add(Instance(type, step.ElementKey, ("icon", string.Empty, "Umbraco.TextBox")));
            }

            DocumentProperty(cards, "raw:cards");
            BlockValue("raw:cards", [.. instances]);

            var check = Check(RequirementLevel.Mandatory, check: checkType);
            var targets = steps
                .Select(s => Target(new InMemoryContentCheckSnapshot(s.ElementKey, "card").SetValue("icon", string.Empty), [s], check))
                .ToList();
            var stored = steps
                .Select(s => StoredFor(check, ContentCheckStatus.Fail, [s], "icon", instruction: instruction))
                .ToArray();
            Arrange([Target(Root, []), .. targets], stored);
        }

        protected static Mock<IContentType> Element(string name) => NamedContentType(name, [NamedPropertyType("icon", "Icon")]);
    }

    [TestFixture]
    public class GivenARequiredFieldMissingInOneBlock : BlocksScenario
    {
        [SetUp]
        public void SetUp() => ArrangeBlocks(RequiredPropertyCheck(), Element("Card"));

        [Test]
        public void TheInstructionIsLeftOpenForTheBlocksName()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add an icon"));
        }

        [Test]
        public void TheRowSaysItNamesTheBlock()
        {
            Assert.That(Summary.MustFix.Single().NamesBlock, Is.True);
        }

        [Test]
        public void ABlockWithNoShortTextIsNamedByItsElementTypeWithoutAnIndex()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().Path.Single().FallbackLabel, Is.EqualTo("Card"));
        }
    }

    [TestFixture]
    public class GivenARequiredFieldMissingInTwoBlocksOfOneType : BlocksScenario
    {
        [SetUp]
        public void SetUp()
        {
            var card = Element("Card");
            ArrangeBlocks(RequiredPropertyCheck(), card, card);
        }

        [Test]
        public void TheInstructionCountsTheBlocksWithThePluralTypeName()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add an icon to 2 cards"));
        }

        [Test]
        public void TheRowDoesNotAskForABlockName()
        {
            Assert.That(Summary.MustFix.Single().NamesBlock, Is.False);
        }
    }

    [TestFixture]
    public class GivenARequiredFieldResultWithNoInstructionInOneBlock : BlocksScenario
    {
        [SetUp]
        public void SetUp() => ArrangeBlocksWithInstruction(RequiredPropertyCheck(), null, Element("Card"));

        [Test]
        public void TheRowIsTheChecksNameWithNoBlockNameAsked()
        {
            Assert.That(Summary.MustFix.Single().NamesBlock, Is.False);
        }

        [Test]
        public void TheInstructionIsTheChecksName()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Required property"));
        }
    }

    [TestFixture]
    public class GivenARequiredFieldResultWithNoInstructionInTwoBlocksOfOneType : BlocksScenario
    {
        [SetUp]
        public void SetUp()
        {
            var card = Element("Card");
            ArrangeBlocksWithInstruction(RequiredPropertyCheck(), null, card, card);
        }

        [Test]
        public void TheInstructionIsTheChecksNameWithNoCount()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Required property"));
        }
    }

    [TestFixture]
    public class GivenARequiredFieldMissingInBlocksOfTwoTypes : BlocksScenario
    {
        [SetUp]
        public void SetUp() => ArrangeBlocks(RequiredPropertyCheck(), Element("Card"), Element("Banner"));

        [Test]
        public void TheInstructionCountsPlaces()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add an icon in 2 places"));
        }
    }

    [TestFixture]
    public class GivenAnotherChecksInstructionFailingInTwoBlocksOfOneType : BlocksScenario
    {
        [SetUp]
        public void SetUp()
        {
            var card = Element("Card");
            ArrangeBlocks(null, card, card);
        }

        [Test]
        public void TheInstructionIsLeftAsTheCheckWroteIt()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add an icon"));
        }
    }

    [TestFixture]
    public class GivenARequiredFieldMissingOnThePageItself : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            var check = Check(RequirementLevel.Mandatory, check: RequiredPropertyCheck());
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, instruction: "Add a meta description"));
        }

        [Test]
        public void TheInstructionIsLeftAsTheCheckWroteIt()
        {
            Assert.That(Summary.MustFix.Single().Instruction, Is.EqualTo("Add a meta description"));
        }

        [Test]
        public void TheRowDoesNotAskForABlockName()
        {
            Assert.That(Summary.MustFix.Single().NamesBlock, Is.False);
        }
    }
}
