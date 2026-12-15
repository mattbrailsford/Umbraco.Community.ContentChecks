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
        public async Task SetUp() => _result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, displayName: "Title");

        [Test]
        public void TheInstructionReadsAddATitle()
        {
            Assert.That(_result.Instruction, Is.EqualTo("Add a title"));
        }
    }

    [TestFixture]
    public class GivenAnEmptyRequiredFieldWhoseDisplayNameDiffersFromItsAlias
    {
        [Test]
        public async Task TheInstructionUsesTheLowerCasedDisplayName()
        {
            var result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, displayName: "Meta Description");
            Assert.That(result.Instruction, Is.EqualTo("Add a meta description"));
        }

        [Test]
        public async Task AnAcronymKeepsItsCapitals()
        {
            var result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, displayName: "SEO Title");
            Assert.That(result.Instruction, Is.EqualTo("Add an SEO title"));
        }

        [Test]
        public async Task APluralDisplayNameTakesNoArticle()
        {
            var result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, displayName: "Meta Keywords");
            Assert.That(result.Instruction, Is.EqualTo("Add meta keywords"));
        }

        [Test]
        public async Task AVowelLetterGivesAn()
        {
            var result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, displayName: "Icon");
            Assert.That(result.Instruction, Is.EqualTo("Add an icon"));
        }

        [Test]
        public async Task TheInstructionFallsBackToTheAliasWithoutADisplayName()
        {
            var result = await FourChecks.RunRequiredPropertyAsync(title: string.Empty, alias: "metaDescription");
            Assert.That(result.Instruction, Is.EqualTo("Add a metaDescription"));
        }
    }

    [TestFixture]
    public class GivenAPageWithTwoImagesThatHaveNoAltText
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunImageAltTextAsync(FourChecks.TwoImagesWithoutAltHtml);

        [Test]
        public void TheInstructionAsksToDescribeTwoImages()
        {
            Assert.That(_result.Instruction, Is.EqualTo("Give 2 images a description for people who can't see them"));
        }
    }

    [TestFixture]
    public class GivenAPageWithNoH1Heading
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunH1HeadingAsync(FourChecks.NoH1Html);

        [Test]
        public void TheInstructionAsksForOneMainHeading()
        {
            Assert.That(_result.Instruction, Is.EqualTo("Add one main heading to the page"));
        }
    }

    [TestFixture]
    public class GivenAFailingRubricCheckWithAnInstructionConfigured
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunRubricAsync(trueProbability: 0.2, instruction: FourChecks.RubricInstruction);

        [Test]
        public void TheInstructionIsTheConfiguredText()
        {
            Assert.That(_result.Instruction, Is.EqualTo(FourChecks.RubricInstruction));
        }
    }

    [TestFixture]
    public class GivenAFailingRubricCheckWithNoInstructionConfigured
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunRubricAsync(trueProbability: 0.2);

        [Test]
        public void TheInstructionPointsToTheRubric()
        {
            Assert.That(_result.Instruction, Is.EqualTo("Rewrite this to meet the rubric below."));
        }
    }

    [TestFixture]
    public class GivenARubricCheckThatFails
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunRubricAsync(trueProbability: 0.2);

        [Test]
        public void TheGuidanceIsTheRubric()
        {
            Assert.That(_result.Guidance, Is.EqualTo(FourChecks.Rubric));
        }
    }

    [TestFixture]
    public class GivenARubricCheckThatPasses
    {
        private ContentCheckResult _result = null!;

        [SetUp]
        public async Task SetUp() => _result = await FourChecks.RunRubricAsync(trueProbability: 0.9, instruction: FourChecks.RubricInstruction);

        [Test]
        public void TheGuidanceIsNull()
        {
            Assert.That(_result.Guidance, Is.Null);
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
        public void TheRequiredPropertyMessageIsUnchanged()
            => Assert.That(_requiredProperty.Message, Is.EqualTo("'title' has no value."));

        [Test]
        public void TheImageAltTextMessageIsUnchanged()
            => Assert.That(_imageAltText.Message, Is.EqualTo("2 of 2 image(s) are missing alt text: a.jpg, b.jpg."));

        [Test]
        public void TheH1HeadingMessageIsUnchanged()
            => Assert.That(_h1Heading.Message, Is.EqualTo("The page has no H1 heading."));

        [Test]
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
        public void TheRequiredPropertyResultHasNoInstruction()
        {
            Assert.That(_requiredProperty.Instruction, Is.Null);
        }

        [Test]
        public void TheImageAltTextResultHasNoInstruction()
        {
            Assert.That(_imageAltText.Instruction, Is.Null);
        }

        [Test]
        public void TheH1HeadingResultHasNoInstruction()
        {
            Assert.That(_h1Heading.Instruction, Is.Null);
        }

        [Test]
        public void TheRubricResultHasNoInstruction()
        {
            Assert.That(_rubric.Instruction, Is.Null);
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
        public void ItLoadsWithNoInstruction()
        {
            Assert.That(_result.Instruction, Is.Null);
        }

        [Test]
        public void ItLoadsWithNoGuidance()
        {
            Assert.That(_result.Guidance, Is.Null);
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

        public const string RubricInstruction = "Name the person who gave the quote.";

        public const string Rubric = "Quotes must name a person.";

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

        private static InMemoryContentCheckSnapshot Page(string title, string? displayName, string alias)
        {
            var page = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page").SetValue(alias, title);
            return displayName is null ? page : page.SetPropertyName(alias, displayName);
        }

        public static Task<ContentCheckResult> RunRequiredPropertyAsync(string title, string? displayName = null, string alias = "title")
            => new RequiredPropertyCheck(Infrastructure()).EvaluateAsync(
                new ContentCheckContext { Content = Page(title, displayName, alias) },
                Config(new RequiredPropertyCheckConfig { PropertyAlias = alias }),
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

        public static Task<ContentCheckResult> RunRubricAsync(double trueProbability, string? instruction = null)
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
                Config(new RubricContentCheckConfig { PropertyAlias = "body", Rubric = Rubric, Threshold = 0.7, Instruction = instruction }),
                CancellationToken.None);
        }
    }
}
