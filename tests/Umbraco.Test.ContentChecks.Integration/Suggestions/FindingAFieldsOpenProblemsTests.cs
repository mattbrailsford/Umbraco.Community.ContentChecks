// SF1 — Find a field's open problems
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// The open problems the suggestion service finds for one field, resolved from DI on the booted
/// test site.
/// </summary>
/// <remarks>
/// The page's Textbox <c>title</c> stands in for the Search description and Page title fields.
/// Search appearance reads the saved page's HTML, which can't judge an unsaved value, so a
/// property-based title length check stands in for it where a value is tried.
/// </remarks>
public class FindingAFieldsOpenProblemsTests
{
    private const string TitleLengthAlias = "title-length-test";
    private const string TitleGuidance = "A page title is short and says what the page is about.";

    private static readonly Guid _faqKey = Guid.Parse("00000000-0000-0000-0000-0000000000f1");

    // A property-based stand-in for the search-appearance title length criterion; counts its runs.
    [ContentCheck(TitleLengthAlias, "Title length", Cost = ContentCheckCost.Free, Kind = ContentCheckKind.Deterministic)]
    private sealed class TitleLengthCheck : PropertyContentCheckBase<TitleLengthCheck.Config>
    {
        public TitleLengthCheck(IContentCheckInfrastructure infrastructure)
            : base(infrastructure)
        {
        }

        public static int Runs { get; set; }

        public override string Description => "Fails when the title is over 60 characters.";

        protected override Task<ContentCheckResult> EvaluateAsync(
            ContentCheckContext context, Config config, CancellationToken cancellationToken)
        {
            Runs++;
            var target = new ContentCheckTarget { PropertyAlias = "title", Culture = context.Culture, Segment = context.Segment };
            var title = context.Content.GetValue<string>("title", context.Culture, context.Segment) ?? string.Empty;
            return Task.FromResult(title.Length > 60
                ? new ContentCheckResult
                {
                    Status = ContentCheckStatus.Fail,
                    Message = "The title is too long.",
                    Instruction = "Shorten the page title to 60 characters",
                    Guidance = TitleGuidance,
                    Targets = [target],
                }
                : new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "The title fits.", Targets = [target] });
        }

        public sealed class Config
        {
        }
    }

    private sealed class CountingWriter : IContentCheckSuggestionWriter
    {
        public int Calls { get; private set; }

        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public Task<ContentCheckSuggestionWriteResult> WriteAsync(
            ContentCheckSuggestionWriteRequest request, CancellationToken cancellationToken)
        {
            Calls++;
            throw new InvalidOperationException("The writer should not be asked.");
        }

        public Task<string?> PlaceAsync(
            IContent page,
            string? rootValue,
            IReadOnlyList<ContentCheckLocationStep> path,
            string fieldAlias,
            string editorAlias,
            string value,
            string? culture,
            string? segment,
            CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult<string?>(value);
        }
    }

    private abstract class FindingScenario : SuggestionScenario
    {
        protected CountingWriter Writer { get; } = new();

        protected ContentCheckSuggestionService Service => new(Locator, Finder, Writer);

        private ContentCheckFieldLocator Locator => new(
            GetRequiredService<ContentCheckElementSourceCollection>(),
            GetRequiredService<IContentTypeService>(),
            GetRequiredService<IPropertyEditorSchemaService>(),
            GetRequiredService<ILanguageService>());

        private ContentCheckOpenProblemFinder Finder => new(
            GetRequiredService<IContentCheckResolutionService>(),
            ResolutionService,
            GetRequiredService<IContentCheckRunner>(),
            GetRequiredService<IContentCheckResultService>());

        protected static ContentCheckLocationStep Step(string alias, Guid key) => new() { PropertyAlias = alias, ElementKey = key };

        protected static ContentCheckPolicyCheck TitleLength()
            => new() { CheckTypeAlias = TitleLengthAlias, Config = new ContentCheckConfig(), RequirementLevel = RequirementLevel.Recommended };

        protected override void CustomTestSetup(IUmbracoBuilder builder)
        {
            base.CustomTestSetup(builder);
            builder.ContentChecks().Add<TitleLengthCheck>();
            builder.Services.AddSingleton<IContentCheckSuggestionWriter>(Writer);
            TitleLengthCheck.Runs = 0;
        }

        protected static int CheckRuns => TitleLengthCheck.Runs;

        protected static void ResetCheckRuns() => TitleLengthCheck.Runs = 0;

        /// <summary>The page's saved top-level value of a property.</summary>
        protected string? SavedValue(string alias) => Page.GetValue<string>(alias);

        protected async Task<IReadOnlyList<ContentCheckOpenProblem>> FindProblemsAsync(
            string field,
            string? topLevelValue,
            params ContentCheckLocationStep[] path)
        {
            var located = await new ContentCheckFieldLocator(
                GetRequiredService<ContentCheckElementSourceCollection>(),
                GetRequiredService<IContentTypeService>(),
                GetRequiredService<IPropertyEditorSchemaService>(),
                GetRequiredService<ILanguageService>()).FindFieldAsync(Page, field, path, topLevelValue, null, null);
            Assert.That(located.Field, Is.Not.Null, "Setup failed: the field wasn't found.");
            return await Service.FindOpenProblemsAsync(Page, located.Field!, path, topLevelValue, null, null, CancellationToken.None);
        }
    }

    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    private class GivenASavedValueWithAStoredFailingResult : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(string.Empty, RequiredProperty("title"));
            await StoreResultsAsync();

            _problems = await FindProblemsAsync("title", SavedValue("title"));
        }

        [Test]
        public void TheProblemsAreTheStoredFailingResultsForThatField()
            => Assert.That(_problems.Select(p => p.CheckTypeAlias), Is.EqualTo(new[] { "required-property" }));
    }

    // AC2
    [TestFixture]
    private class GivenASavedValueWithStoredResults : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(new string('a', 85), TitleLength());
            await StoreResultsAsync();
            ResetCheckRuns();

            _problems = await FindProblemsAsync("title", SavedValue("title"));
        }

        [Test]
        public void NoCheckRuns() => Assert.That(CheckRuns, Is.Zero);

        [Test]
        public void TheStoredProblemIsStillFound()
            => Assert.That(_problems.Select(p => p.Instruction), Is.EqualTo(new[] { "Shorten the page title to 60 characters" }));
    }

    // AC3
    [TestFixture]
    private class GivenAnUnsavedPageTitleOver60Characters : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(new string('a', 40), TitleLength());
            await StoreResultsAsync();
            ResetCheckRuns();

            _problems = await FindProblemsAsync("title", new string('a', 85));
        }

        [Test]
        public void TheProblemsIncludeShortenThePageTitle()
            => Assert.That(_problems.Select(p => p.Instruction), Does.Contain("Shorten the page title to 60 characters"));

        [Test]
        public void TheChecksRanOnTheNewValue() => Assert.That(CheckRuns, Is.GreaterThan(0));
    }

    // A check's guidance (a rubric, say) is what the writer needs to know what the check requires.
    [TestFixture]
    private class GivenAStoredFailingResultThatCarriesGuidance : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(new string('a', 85), TitleLength());
            await StoreResultsAsync();

            _problems = await FindProblemsAsync("title", SavedValue("title"));
        }

        [Test]
        public void TheProblemCarriesTheGuidance()
            => Assert.That(_problems.Select(p => p.Guidance), Is.EqualTo(new[] { TitleGuidance }));

        [Test]
        public void TheGuidanceReachesTheWriterRequest()
            => Assert.That(_problems.Select(p => p.ToSuggestionProblem().Guidance), Is.EqualTo(new[] { TitleGuidance }));
    }

    [TestFixture]
    private class GivenAnUnsavedValueFailingACheckThatCarriesGuidance : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(new string('a', 40), TitleLength());
            await StoreResultsAsync();

            _problems = await FindProblemsAsync("title", new string('a', 85));
        }

        [Test]
        public void TheProblemCarriesTheGuidance()
            => Assert.That(_problems.Select(p => p.Guidance), Is.EqualTo(new[] { TitleGuidance }));
    }

    // AC4
    [TestFixture]
    private class GivenFailingChecksOnTwoFields : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(string.Empty, RequiredProperty("title"), RequiredProperty("author"));
            Page.SetValue("author", string.Empty);
            ContentService.Save(Page);
            await StoreResultsAsync();

            _problems = await FindProblemsAsync("title", SavedValue("title"));
        }

        [Test]
        public void OnlyTheProblemOfThatFieldIsReturned()
            => Assert.That(_problems.Select(p => p.PropertyAlias), Is.EqualTo(new[] { "title" }));

        [Test]
        public void TheOtherFieldsProblemIsLeftOut() => Assert.That(_problems, Has.Count.EqualTo(1));
    }

    // AC5
    [TestFixture]
    private class GivenAnEmptyFaqAnswerTwoBlocksDeep : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateFaqPageAsync();
            await StoreResultsAsync();

            _problems = await FindProblemsAsync(
                "answer", SavedValue("contentRows"), Step("contentRows", _faqKey), Step("items", FaqItemKey));
        }

        [Test]
        public void AddAnAnswerIsReturned()
            => Assert.That(_problems.Select(p => p.Instruction), Does.Contain("Add an answer"));
    }

    // AC5 (block path)
    [TestFixture]
    private class GivenTwoFaqItemsOfOneTypeBothFailing : FindingScenario
    {
        private static readonly Guid _secondItemKey = Guid.Parse("00000000-0000-0000-0000-0000000000a2");

        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateFaqPageAsync();

            // Add a second, also empty, FAQ item beside the first inside the FAQ block's items list.
            var rows = JsonNode.Parse(ContentRowsWithAnAnswer(string.Empty))!;
            var faqValues = rows["contentData"]![0]!["values"]!.AsArray();
            var items = JsonNode.Parse(faqValues[0]!["value"]!.GetValue<string>())!;
            var second = JsonNode.Parse(items["contentData"]![0]!.ToJsonString())!;
            second["key"] = _secondItemKey;
            items["contentData"]!.AsArray().Add(second);
            items["layout"]![Constants.PropertyEditors.Aliases.BlockList]!.AsArray().Add(new JsonObject { ["contentKey"] = _secondItemKey });
            items["expose"]!.AsArray().Add(new JsonObject { ["contentKey"] = _secondItemKey, ["culture"] = null, ["segment"] = null });
            faqValues[0]!["value"] = items.ToJsonString();
            Page.SetValue("contentRows", rows.ToJsonString());
            ContentService.Save(Page);
            await StoreResultsAsync();

            _problems = await FindProblemsAsync(
                "answer", SavedValue("contentRows"), Step("contentRows", _faqKey), Step("items", _secondItemKey));
        }

        [Test]
        public void OnlyThatBlocksProblemIsReturned()
        {
            Assert.That(_problems, Has.Count.EqualTo(1));
            Assert.That(_problems[0].Path.Last().ElementKey, Is.EqualTo(_secondItemKey));
        }
    }

    // AC6
    [TestFixture]
    private class GivenAPageLevelPlaceholderCheckTargetingABlockField : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateFaqPageAsync();
            await PolicyService.SavePolicyAsync(new ContentCheckPolicy
            {
                Alias = "page-placeholder-policy",
                Name = "Page placeholder policy",
                ContentTypeKey = Page.ContentType.Key,
                Checks = [new ContentCheckPolicyCheck { CheckTypeAlias = "placeholder-text", Config = new ContentCheckConfig() }],
            });
            Page.SetValue("contentRows", ContentRowsWithAnAnswer("Lorem ipsum dolor sit amet"));
            ContentService.Save(Page);
            await StoreResultsAsync();

            _problems = await FindProblemsAsync(
                "answer", SavedValue("contentRows"), Step("contentRows", _faqKey), Step("items", FaqItemKey));
        }

        [Test]
        public void ThatCriterionsProblemIsReturned()
            => Assert.That(_problems.Select(p => p.CheckTypeAlias), Does.Contain("placeholder-text"));
    }

    // AC7
    [TestFixture]
    private class GivenOpenProblemsAtEveryRequirementLevel : FindingScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(
                title: string.Empty,
                RequiredProperty("title", RequirementLevel.Optional),
                RequiredProperty("title", RequirementLevel.Mandatory),
                RequiredProperty("title", RequirementLevel.Recommended));
            await StoreResultsAsync();

            _problems = await FindProblemsAsync("title", string.Empty);
        }

        [Test]
        public void TheyAreOrderedMandatoryRecommendedOptional()
            => Assert.That(
                _problems.Select(p => p.RequirementLevel),
                Is.EqualTo(new[] { RequirementLevel.Mandatory, RequirementLevel.Recommended, RequirementLevel.Optional }));
    }

    // ---------------------------------------------------------------- Sad path

    // AC8
    [TestFixture]
    private class GivenAFieldWithNoOpenProblems : FindingScenario
    {
        private ContentCheckSuggestionOutcome _outcome = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: "A real title", RequiredProperty("title"));
            await StoreResultsAsync();

            var attempt = await Service.SuggestAsync(Page, "title", [], "A real title", null, null, [], CancellationToken.None);
            _outcome = attempt.Result;
        }

        [Test]
        public void TheOutcomeIsNothingToFix() => Assert.That(_outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NothingToFix));

        [Test]
        public void TheWriterIsNotCalled() => Assert.That(Writer.Calls, Is.Zero);
    }
}
