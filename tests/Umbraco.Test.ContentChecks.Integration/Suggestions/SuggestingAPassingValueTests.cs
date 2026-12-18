// SF3 — Suggest a value that passes
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// The write and re-check loop of <c>ContentCheckSuggestionService</c> on the booted test site, with a
/// scripted fake <c>IContentCheckSuggestionWriter</c>.
/// </summary>
/// <remarks>
/// The page's Textbox <c>title</c> stands in for the Search description. "Add a title" (the required
/// check) stands in for "Add a search description".
/// </remarks>
public class SuggestingAPassingValueTests
{
    private const string AddATitle = "Add a title";

    private abstract class SuggestingScenario : SuggestionScenario
    {
        protected Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus> Attempt { get; private set; }

        protected ContentCheckSuggestionOutcome Outcome => Attempt.Result;

        protected async Task SuggestAsync(
            ScriptedSuggestionWriter? writer,
            string? titleNow,
            params string[] earlierSuggestions)
            => Attempt = await CreateSuggestionService(writer)
                .SuggestAsync(Page, "title", [], titleNow, null, null, earlierSuggestions, CancellationToken.None);
    }

    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    private class GivenOneOpenProblemAndAFirstValueThatFixesIt : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync(ScriptedSuggestionWriter.Writing("A real title"), string.Empty);
        }

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));

        [Test]
        public void TheValueIsThatValue() => Assert.That(Outcome.Value, Is.EqualTo("A real title"));

        [Test]
        public void TheAttemptSucceeds() => Assert.That(Attempt.Success, Is.True);
    }

    // AC2
    [TestFixture]
    private class GivenAFirstValueThatFixesAddATitle : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync(ScriptedSuggestionWriter.Writing("A real title"), string.Empty);
        }

        [Test]
        public void FixedHoldsThatInstruction() => Assert.That(Outcome.Fixed, Is.EqualTo(new[] { AddATitle }));
    }

    // AC3
    [TestFixture]
    private class GivenTwoOpenProblemsAndAValueThatFixesOne : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(string.Empty, RequiredProperty("title"), Contains("title", "launch"));
            await SuggestAsync(ScriptedSuggestionWriter.Writing("A real title"), string.Empty);
        }

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));

        [Test]
        public void TheOtherProblemIsStillOpen() => Assert.That(Outcome.StillOpen, Is.EqualTo(new[] { "Mention \"launch\"" }));

        [Test]
        public void TheFixedProblemIsListed() => Assert.That(Outcome.Fixed, Is.EqualTo(new[] { AddATitle }));
    }

    // AC4
    [TestFixture]
    private class GivenAFirstValueThatFixesNothingAndASecondThatFixesIt : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Writing(string.Empty, "A real title");
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheOutcomeIsSuggestedWithTheSecondValue()
            => Assert.That((Outcome.Status, Outcome.Value), Is.EqualTo((ContentCheckSuggestionStatus.Suggested, "A real title")));

        [Test]
        public void TheWriterWasCalledTwice() => Assert.That(_writer.WriteCalls, Is.EqualTo(2));
    }

    // AC5
    [TestFixture]
    private class GivenAFirstValueThatFails : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"), Contains("title", "launch", RequirementLevel.Optional));
            _writer = ScriptedSuggestionWriter.Writing(string.Empty, "A launch title");
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheFirstRequestHoldsBothProblemsMandatoryFirst()
            => Assert.That(_writer.Requests[0].Problems.Select(p => p.Instruction), Is.EqualTo(new[] { AddATitle, "Mention \"launch\"" }));

        [Test]
        public void TheSecondRequestHoldsTheProblemsStillOpen()
            => Assert.That(_writer.Requests[1].Problems.Select(p => p.Instruction), Is.EqualTo(new[] { AddATitle, "Mention \"launch\"" }));

        [Test]
        public void TheSecondRequestIsToldTheFirstValueFailed()
            => Assert.That(_writer.Requests[1].EarlierSuggestions, Is.EqualTo(new[] { string.Empty }));
    }

    // AC5 (only what is still open is asked again)
    [TestFixture]
    private class GivenAFirstValueThatFixesOneOfTwoProblemsButBreaksACheck : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(string.Empty, RequiredProperty("title"), AtMost("title", 10), Contains("title", "go"));
            _writer = ScriptedSuggestionWriter.Writing("A much longer title", "Go now");
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheSecondRequestHoldsWhatIsStillOpenAndWhatTheFirstValueBroke()
            => Assert.That(
                _writer.Requests[1].Problems.Select(p => p.Instruction),
                Is.EquivalentTo(new[] { "Mention \"go\"", "Shorten it to 10 characters" }));

        [Test]
        public void TheOutcomeIsSuggestedWithTheSecondValue() => Assert.That(Outcome.Value, Is.EqualTo("Go now"));
    }

    // AC6
    [TestFixture]
    private class GivenOneEarlierSuggestion : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Writing("A real title");
            await SuggestAsync(_writer, string.Empty, "An earlier title");
        }

        [Test]
        public void TheWriterRequestHoldsItAsAValueNotToRepeat()
            => Assert.That(_writer.Requests[0].EarlierSuggestions, Is.EqualTo(new[] { "An earlier title" }));
    }

    // AC7
    [TestFixture]
    private class GivenARequestWithAnUnsavedFieldValue : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync("Saved title", Contains("title", "launch"));
            await SuggestAsync(ScriptedSuggestionWriter.Writing("Unsaved title launch"), "Unsaved title");
        }

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));

        [Test]
        public void BasedOnIsThatUnsavedValue() => Assert.That(Outcome.BasedOn, Is.EqualTo("Unsaved title"));
    }

    // ---------------------------------------------------------------- Sad path

    // AC8
    [TestFixture]
    private class GivenTwoValuesThatEachBreakACheckThatPassedBefore : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            // Empty fails the required check and passes "at most 10 characters"; both values fix the first
            // and fail the second.
            await CreatePageAsync(string.Empty, RequiredProperty("title"), AtMost("title", 10));
            await SuggestAsync(ScriptedSuggestionWriter.Writing("A title that is far too long", "Another title that is too long"), string.Empty);
        }

        [Test]
        public void TheOutcomeIsNoPassingValue() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NoPassingValue));

        [Test]
        public void NoValueIsReturned() => Assert.That(Outcome.Value, Is.Null);

        [Test]
        public void TheAttemptStillSucceeds() => Assert.That(Attempt.Success, Is.True);
    }

    // AC9
    [TestFixture]
    private class GivenAWriterWhoseValuesNeverPass : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Writing(string.Empty);
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheWriterIsCalledExactlyTwice() => Assert.That(_writer.WriteCalls, Is.EqualTo(2));

        [Test]
        public void TheOutcomeIsNoPassingValue() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NoPassingValue));

        [Test]
        public void WhatIsStillOpenIsListed() => Assert.That(Outcome.StillOpen, Is.EqualTo(new[] { AddATitle }));
    }

    // ---------------------------------------------------------------- Other ways a request ends
    [TestFixture]
    private class GivenAWriterThatDeclines : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Answering(ContentCheckSuggestionWriteResult.Decline("What is the page about?"));
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheOutcomeIsDeclinedWithItsReason()
            => Assert.That((Outcome.Status, Outcome.Reason), Is.EqualTo((ContentCheckSuggestionStatus.Declined, "What is the page about?")));

        [Test]
        public void TheWriterIsNotAskedAgain() => Assert.That(_writer.WriteCalls, Is.EqualTo(1));
    }

    [TestFixture]
    private class GivenAWriterThatFails : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync(
                ScriptedSuggestionWriter.Answering(
                    ContentCheckSuggestionWriteResult.Failed(ContentCheckSuggestionFailureCategory.RateLimited, "429 from the provider")),
                string.Empty);
        }

        [Test]
        public void TheAttemptFailsAsWriterFailed()
            => Assert.That(Attempt.Status, Is.EqualTo(ContentCheckSuggestionOperationStatus.WriterFailed));

        [Test]
        public void TheOutcomeCarriesTheCategory() => Assert.That(Outcome.FailureCategory, Is.EqualTo(ContentCheckSuggestionFailureCategory.RateLimited));

        [Test]
        public void TheOutcomeCarriesTheDetailsForLogging() => Assert.That(Outcome.FailureDetails, Is.EqualTo("429 from the provider"));
    }

    [TestFixture]
    private class GivenNoWriter : SuggestingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync(null, string.Empty);
        }

        [Test]
        public void TheAttemptFailsAsWriterUnavailable()
            => Assert.That(Attempt.Status, Is.EqualTo(ContentCheckSuggestionOperationStatus.WriterUnavailable));
    }

    [TestFixture]
    private class GivenAWriterThatIsNotAvailable : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Writing("x");
            _writer.Available = false;
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheAttemptFailsAsWriterUnavailable()
            => Assert.That(Attempt.Status, Is.EqualTo(ContentCheckSuggestionOperationStatus.WriterUnavailable));

        [Test]
        public void TheWriterIsNotAskedToWrite() => Assert.That(_writer.WriteCalls, Is.Zero);
    }

    [TestFixture]
    private class GivenAFieldWithNothingToFix : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: "A real title", RequiredProperty("title"));
            _writer = ScriptedSuggestionWriter.Writing("x");
            await SuggestAsync(_writer, "A real title");
        }

        [Test]
        public void TheOutcomeIsNothingToFix() => Assert.That(Outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NothingToFix));

        [Test]
        public void TheWriterIsNotCalled() => Assert.That(_writer.WriteCalls, Is.Zero);
    }

    [TestFixture]
    private class GivenAFieldOnAPageWithOtherTextFields : SuggestingScenario
    {
        private ScriptedSuggestionWriter _writer = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            Page.SetValue("author", "Ada Lovelace");
            ContentService.Save(Page);
            _writer = ScriptedSuggestionWriter.Writing("A real title");
            await SuggestAsync(_writer, string.Empty);
        }

        [Test]
        public void TheWriterHearsThePageName() => Assert.That(_writer.Requests[0].Page.PageName, Is.EqualTo("Home"));

        [Test]
        public void TheWriterHearsTheFieldName() => Assert.That(_writer.Requests[0].Page.FieldName, Is.EqualTo("Title"));

        [Test]
        public void TheWriterHearsTheOtherTextFieldsThatHaveAValue()
            => Assert.That(
                _writer.Requests[0].Page.OtherFields.Select(f => (f.Key, f.Value)),
                Is.EquivalentTo(new[] { ("Author", "Ada Lovelace"), ("Body text", "This is the welcome message on the first page") }));
    }
}
