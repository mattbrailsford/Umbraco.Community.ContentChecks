using System.Text.Json.Nodes;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// A suggestion for a culture-variant field inside a block of an invariant Block List, on a culture-variant
/// page: the block list is shared, and the block's own values and expose entries carry the language.
/// </summary>
public class SuggestingInsideAVariantBlockTests
{
    private abstract class VariantBlockScenario : SuggestionScenario
    {
        protected ScriptedSuggestionWriter Writer { get; } = ScriptedSuggestionWriter.Writing("Yes, it is open source.");

        protected IReadOnlyList<ContentCheckLocationStep> Path => [new() { PropertyAlias = "faqBlocks", ElementKey = VariantBlockKey }];

        // The block list with the Danish answer filled in: what a real writer would place.
        protected string WithDanishAnswer(string answer)
        {
            var value = JsonNode.Parse(VariantBlocksValue)!;
            var danishAnswer = value["contentData"]![0]!["values"]!.AsArray()
                .Single(v => v!["alias"]!.GetValue<string>() == "answer" && v["culture"]!.GetValue<string>() == "da-DK")!;
            danishAnswer["value"] = answer;
            return value.ToJsonString();
        }

        private protected ContentCheckFieldLocator Locator => new(
            GetRequiredService<ContentCheckElementSourceCollection>(),
            GetRequiredService<IContentTypeService>(),
            GetRequiredService<IPropertyEditorSchemaService>(),
            GetRequiredService<ILanguageService>());
    }

    [TestFixture]
    private class GivenTheDanishAnswerIsAsked : VariantBlockScenario
    {
        private ContentCheckFieldLookupResult _located = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantBlockPageAsync();
            _located = await Locator.FindFieldAsync(Page, "answer", Path, VariantBlocksValue, "da-DK", null);
        }

        [Test]
        public void TheFieldIsFound() => Assert.That(_located.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));

        [Test]
        public void ItIsTheDanishValue() => Assert.That(_located.Field?.Culture, Is.EqualTo("da-DK"));

        [Test]
        public void ItsSiblingIsTheDanishHeading()
            => Assert.That(_located.Field!.OtherFields!.Select(f => f.Value), Is.EqualTo(new[] { "Er Umbraco open source?" }));
    }

    [TestFixture]
    private class GivenASuggestionForTheDanishAnswer : VariantBlockScenario
    {
        private ContentCheckSuggestionOutcome _outcome = null!;
        private Cms.Core.Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus> _attempt;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantBlockPageAsync();
            var writer = ScriptedSuggestionWriter.WritingButPlacingAs(
                WithDanishAnswer("Yes, it is open source."), "Yes, it is open source.");
            _attempt = await CreateSuggestionService(writer)
                .SuggestAsync(Page, "answer", Path, VariantBlocksValue, "da-DK", null, [], CancellationToken.None);
            _outcome = _attempt.Result!;
        }

        [Test]
        public void TheOperationSucceeds() => Assert.That(_attempt.Status, Is.EqualTo(ContentCheckSuggestionOperationStatus.Success));

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(_outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));
    }

    [TestFixture]
    private class GivenTheOpenProblemsOfTheDanishAnswer : VariantBlockScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantBlockPageAsync();
            var located = await Locator.FindFieldAsync(Page, "answer", Path, VariantBlocksValue, "da-DK", null);
            _problems = await CreateSuggestionService(Writer)
                .FindOpenProblemsAsync(Page, located.Field!, Path, VariantBlocksValue, "da-DK", null, CancellationToken.None);
        }

        [Test]
        public void OneProblemIsFound() => Assert.That(_problems, Has.Count.EqualTo(1));

        [Test]
        public void ItNamesTheDanishValue() => Assert.That(_problems.Single().Culture, Is.EqualTo("da-DK"));
    }
}
