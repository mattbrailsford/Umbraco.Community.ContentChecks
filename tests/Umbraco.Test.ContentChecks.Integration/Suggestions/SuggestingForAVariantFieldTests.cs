using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// A suggestion for a culture-variant field: it needs the culture to say which value is meant, and
/// finds only the problems of that culture (the summary asks the same through <c>ContentCheckSuggestibility</c>).
/// </summary>
public class SuggestingForAVariantFieldTests
{
    private abstract class VariantScenario : SuggestionScenario
    {
        protected ScriptedSuggestionWriter Writer { get; } = ScriptedSuggestionWriter.Writing("A real title");

        protected async Task<Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus>> SuggestAsync(string? culture)
            => await CreateSuggestionService(Writer)
                .SuggestAsync(Page, "title", [], string.Empty, culture, null, [], CancellationToken.None);

        protected async Task<IReadOnlyList<ContentCheckOpenProblem>> FindProblemsAsync(string culture)
        {
            var located = await new ContentCheckFieldLocator(
                GetRequiredService<ContentCheckElementSourceCollection>(),
                GetRequiredService<IContentTypeService>(),
                GetRequiredService<IPropertyEditorSchemaService>(),
                GetRequiredService<ILanguageService>()).FindFieldAsync(Page, "title", [], string.Empty, culture, null);
            Assert.That(located.Field, Is.Not.Null, "Setup failed: the field wasn't found.");
            return await CreateSuggestionService(Writer)
                .FindOpenProblemsAsync(Page, located.Field!, [], string.Empty, culture, null, CancellationToken.None);
        }
    }

    [TestFixture]
    private class GivenAVariantFieldAndNoCulture : VariantScenario
    {
        private ContentCheckSuggestionOutcome _outcome = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantPageAsync(string.Empty, RequiredProperty("title"));
            _outcome = (await SuggestAsync(null)).Result;
        }

        [Test]
        public void TheOutcomeIsNotReCheckable() => Assert.That(_outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NotReCheckable));

        [Test]
        public void TheWriterIsNotAsked() => Assert.That(Writer.WriteCalls, Is.Zero);
    }

    [TestFixture]
    private class GivenAVariantFieldAndItsCulture : VariantScenario
    {
        private ContentCheckSuggestionOutcome _outcome = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantPageAsync(string.Empty, RequiredProperty("title"));
            _outcome = (await SuggestAsync("da-DK")).Result;
        }

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(_outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));
    }

    // SF1 AC4: only the problems that name the field's culture
    [TestFixture]
    private class GivenFailingChecksInTwoCultures : VariantScenario
    {
        private IReadOnlyList<ContentCheckOpenProblem> _problems = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreateVariantPageAsync(string.Empty, RequiredProperty("title"));
            await StoreResultsAsync("en-US");
            await StoreResultsAsync("da-DK");

            _problems = await FindProblemsAsync("da-DK");
        }

        [Test]
        public void OnlyOneProblemIsReturned() => Assert.That(_problems, Has.Count.EqualTo(1));

        [Test]
        public void ItIsTheProblemOfThatCulture() => Assert.That(_problems.Single().Culture, Is.EqualTo("da-DK"));
    }
}
