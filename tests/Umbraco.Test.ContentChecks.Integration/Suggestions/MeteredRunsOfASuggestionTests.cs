// SPEC targets: a suggestion runs a Metered check only for a rubric that was failing on the field
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// How often paid (Metered) checks run for one suggestion: once per failing rubric on the field for
/// the first problem search, and once per failing rubric for each re-check. A rubric that passed
/// before, or that never named the field, is not run.
/// </summary>
/// <remarks>
/// The page has three Metered rubrics: one failing on the title, one passing on the title and one
/// failing on the author, a different field. Each run is recorded with the value it read.
/// </remarks>
public class MeteredRunsOfASuggestionTests
{
    private const string UnsavedTitle = "Unsaved title";
    private const string WrittenTitle = "Unsaved alpha saved title";

    private abstract class MeteredScenario : SuggestionScenario
    {
        protected Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus> Attempt { get; private set; }

        protected static IEnumerable<string> RunsOn(string value) => MeteredContainsTextCheck.Runs.Where(r => r.Value == value).Select(r => r.Text);

        protected async Task ArrangeAndSuggestAsync(string? titleNow)
        {
            await CreatePageAsync(
                "Saved title",
                MeteredContains("title", "alpha"),
                MeteredContains("title", "saved"),
                MeteredContains("author", "zzz"));
            await StoreResultsAsync();
            MeteredContainsTextCheck.Runs.Clear();

            Attempt = await CreateSuggestionService(ScriptedSuggestionWriter.Writing(WrittenTitle))
                .SuggestAsync(Page, "title", [], titleNow, null, null, [], CancellationToken.None);
        }
    }

    [TestFixture]
    private class GivenAnUnsavedTitleAndPaidRubrics : MeteredScenario
    {
        [SetUp]
        public async Task SetUp() => await ArrangeAndSuggestAsync(UnsavedTitle);

        [Test]
        public void TheSuggestionWasMade()
            => Assert.That(Attempt.Result.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));

        [Test]
        public void TheFirstSearchRunsOnlyTheRubricThatWasFailingOnTheField()
            => Assert.That(RunsOn(UnsavedTitle), Is.EqualTo(new[] { "alpha" }));

        [Test]
        public void TheReCheckRunsOnlyTheRubricThatWasFailingOnTheField()
            => Assert.That(RunsOn(WrittenTitle), Is.EqualTo(new[] { "alpha" }));

        [Test]
        public void TheRubricOnAnotherFieldIsNeverRun()
            => Assert.That(MeteredContainsTextCheck.Runs.Select(r => r.Text), Does.Not.Contain("zzz"));
    }

    [TestFixture]
    private class GivenTheSavedTitleWithStoredResults : MeteredScenario
    {
        [SetUp]
        public async Task SetUp() => await ArrangeAndSuggestAsync("Saved title");

        [Test]
        public void TheFirstSearchRunsNoCheckAtAll()
            => Assert.That(RunsOn("Saved title"), Is.Empty);

        [Test]
        public void TheReCheckRunsOnlyTheRubricThatWasFailingOnTheField()
            => Assert.That(RunsOn(WrittenTitle), Is.EqualTo(new[] { "alpha" }));
    }
}
