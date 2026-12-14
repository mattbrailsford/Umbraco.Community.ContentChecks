// CORE-1 — Checks say what to do
#pragma warning disable UMBRACOAI_DECISION // Decision capability is experimental -- see docs/ai-integration-spec.md.
using System.Text.Json;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Decision;
using Umbraco.Community.ContentChecks.AI.Checks;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.Markup.Checks;
using Umbraco.Community.ContentChecks.Tests.Unit.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

public class CheckInstructionTests
{
    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenAnEmptyRequiredTitleField
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty);

        [Test]
        [Ignore("Pending")]
        public void TheInstructionReadsAddATitle()
        {
            // Assert.That(_result.Instruction, Is.EqualTo("Add a title"));
            Assert.Fail("Pending: _result.Instruction is \"Add a title\"");
        }
    }

    [TestFixture]
    public class GivenAPageWithTwoImagesThatHaveNoAltText
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunImageAltTextAsync(FourChecks.TwoImagesWithoutAltHtml);

        [Test]
        [Ignore("Pending")]
        public void TheInstructionAsksToDescribeTwoImages()
        {
            // Assert.That(_result.Instruction, Is.EqualTo("Give 2 images a description for people who can't see them"));
            Assert.Fail("Pending: _result.Instruction is \"Give 2 images a description for people who can't see them\"");
        }
    }

    [TestFixture]
    public class GivenAPageWithNoH1Heading
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunH1HeadingAsync(FourChecks.NoH1Html);

        [Test]
        [Ignore("Pending")]
        public void TheInstructionAsksForOneMainHeading()
        {
            // Assert.That(_result.Instruction, Is.EqualTo("Add one main heading to the page"));
            Assert.Fail("Pending: _result.Instruction is \"Add one main heading to the page\"");
        }
    }

    [TestFixture]
    public class GivenARubricCheckWhoseModelReturnsAFailingScoreWithAdvice
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            // Today's Decision API answer (AIBinaryDecisionAnswer) carries only TrueProbability, no
            // advice text. T4 decides where the model's advice comes from and arranges it here.
            _result = await FourChecks.RunRubricAsync(trueProbability: 0.2);
        }

        [Test]
        [Ignore("Pending")]
        public void TheInstructionIsTheModelsAdvice()
        {
            // Assert.That(_result.Instruction, Is.EqualTo(FourChecks.RubricAdvice));
            Assert.Fail("Pending: _result.Instruction is the model's advice text");
        }
    }

    [TestFixture]
    public class GivenAnyOfTheFourChecksFails
    {
        private ContentCheckResult _requiredProperty = null!;
        private ContentCheckResult _imageAltText = null!;
        private ContentCheckResult _h1Heading = null!;
        private ContentCheckResult _rubric = null!;

        [SetUp]
        public async Task SetUp()
        {
            _requiredProperty = await FourChecks.RunRequiredPropertyAsync(title: string.Empty);
            _imageAltText = await FourChecks.RunImageAltTextAsync(FourChecks.TwoImagesWithoutAltHtml);
            _h1Heading = await FourChecks.RunH1HeadingAsync(FourChecks.NoH1Html);
            _rubric = await FourChecks.RunRubricAsync(trueProbability: 0.2);
        }

        [Test]
        [Ignore("Pending")]
        public void TheRequiredPropertyMessageIsUnchanged()
            => Assert.That(_requiredProperty.Message, Is.EqualTo("'title' has no value."));

        [Test]
        [Ignore("Pending")]
        public void TheImageAltTextMessageIsUnchanged()
            => Assert.That(_imageAltText.Message, Is.EqualTo("2 of 2 image(s) are missing alt text: a.jpg, b.jpg."));

        [Test]
        [Ignore("Pending")]
        public void TheH1HeadingMessageIsUnchanged()
            => Assert.That(_h1Heading.Message, Is.EqualTo("The page has no H1 heading."));

        [Test]
        [Ignore("Pending")]
        public void TheRubricMessageIsUnchanged()
            => Assert.That(_rubric.Message, Is.EqualTo($"Scored {0.2:0.00} against a threshold of {0.7:0.00}."));
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenAnyOfTheFourChecksPasses
    {
        private ContentCheckResult _requiredProperty = null!;
        private ContentCheckResult _imageAltText = null!;
        private ContentCheckResult _h1Heading = null!;
        private ContentCheckResult _rubric = null!;

        [SetUp]
        public async Task SetUp()
        {
            _requiredProperty = await FourChecks.RunRequiredPropertyAsync(title: "Welcome");
            _imageAltText = await FourChecks.RunImageAltTextAsync("""<html><body><img src="a.jpg" alt="A cat"></body></html>""");
            _h1Heading = await FourChecks.RunH1HeadingAsync("<html><body><h1>Welcome</h1></body></html>");
            _rubric = await FourChecks.RunRubricAsync(trueProbability: 0.9);
        }

        [Test]
        [Ignore("Pending")]
        public void TheRequiredPropertyResultHasNoInstruction()
        {
            // Assert.That(_requiredProperty.Instruction, Is.Null);
            Assert.Fail("Pending: _requiredProperty.Instruction is null");
        }

        [Test]
        [Ignore("Pending")]
        public void TheImageAltTextResultHasNoInstruction()
        {
            // Assert.That(_imageAltText.Instruction, Is.Null);
            Assert.Fail("Pending: _imageAltText.Instruction is null");
        }

        [Test]
        [Ignore("Pending")]
        public void TheH1HeadingResultHasNoInstruction()
        {
            // Assert.That(_h1Heading.Instruction, Is.Null);
            Assert.Fail("Pending: _h1Heading.Instruction is null");
        }

        [Test]
        [Ignore("Pending")]
        public void TheRubricResultHasNoInstruction()
        {
            // Assert.That(_rubric.Instruction, Is.Null);
            Assert.Fail("Pending: _rubric.Instruction is null");
        }
    }

    [TestFixture]
    public class GivenAStoredResultSavedWithoutAnInstructionField
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public void SetUp()
        {
            // The same default-options round trip Persistence's ContentCheckResultFactory uses for ResultJson.
            const string storedJson = """{"Status":2,"Message":"'title' has no value.","Score":null,"Threshold":null,"NotEvaluatedReason":null,"Targets":[{"PropertyAlias":"title","Culture":null,"Segment":null}]}""";
            _result = JsonSerializer.Deserialize<ContentCheckResult>(storedJson)!;
        }

        [Test]
        [Ignore("Pending")]
        public void ItLoadsWithNoInstruction()
        {
            // Assert.That(_result.Instruction, Is.Null);
            Assert.Fail("Pending: _result.Instruction is null after deserializing");
        }
    }

    /// <summary>
    /// Runs the four checks this story covers through their real <c>EvaluateAsync</c>, with the
    /// same config and context shapes their own tests use.
    /// </summary>
    private static class FourChecks
    {
        public const string TwoImagesWithoutAltHtml = """<html><body><img src="a.jpg"><img src="b.jpg"></body></html>""";

        public const string NoH1Html = "<html><body><h2>Not the main heading</h2></body></html>";

        public const string RubricAdvice = "Name the person who gave the quote.";

        private static IContentCheckInfrastructure Infrastructure()
            => new ContentCheckInfrastructure(new ContentCheckConfigSchemaBuilder(), new ContentCheckConfigResolver());

        private static ContentCheckConfig Config(object config)
            => new() { Config = JsonSerializer.SerializeToElement(config, JsonSerializerOptions.Web) };

        private static ContentCheckMarkupContext MarkupContext(string html)
            => new()
            {
                Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"),
                Markup = new ContentCheckMarkupResult { Success = true, Html = html },
                Document = MarkupTestHelpers.DocumentFor(html),
            };

        public static Task<ContentCheckResult> RunRequiredPropertyAsync(string title)
            => new RequiredPropertyCheck(Infrastructure()).EvaluateAsync(
                new ContentCheckContext { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page").SetValue("title", title) },
                Config(new RequiredPropertyCheckConfig { PropertyAlias = "title" }),
                CancellationToken.None);

        public static Task<ContentCheckResult> RunImageAltTextAsync(string html)
            => new ImageAltTextCheck(Infrastructure()).EvaluateAsync(
                MarkupContext(html),
                Config(new ImageAltTextCheckConfig()),
                CancellationToken.None);

        public static Task<ContentCheckResult> RunH1HeadingAsync(string html)
            => new H1HeadingCheck(Infrastructure()).EvaluateAsync(
                MarkupContext(html),
                Config(new H1HeadingCheckConfig()),
                CancellationToken.None);

        public static Task<ContentCheckResult> RunRubricAsync(double trueProbability)
        {
            var decisionService = new Mock<IAIDecisionService>();
            decisionService
                .Setup(s => s.AskAsync<AIBinaryDecisionAnswer>(
                    It.IsAny<Action<AIDecisionBuilder>>(),
                    It.IsAny<AIDecisionQuestion<AIBinaryDecisionAnswer>>(),
                    It.IsAny<string?>(),
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(new AIDecisionResponse<AIBinaryDecisionAnswer>
                {
                    Answer = new AIBinaryDecisionAnswer { TrueProbability = trueProbability },
                    Answers = new Dictionary<string, AIDecisionAnswer>(),
                });

            return new RubricContentCheck(decisionService.Object, Infrastructure()).EvaluateAsync(
                new ContentCheckContext { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page").SetValue("body", "A quote with no name.") },
                Config(new RubricContentCheckConfig { PropertyAlias = "body", Rubric = "Quotes must name a person.", Threshold = 0.7 }),
                CancellationToken.None);
        }
    }
}
