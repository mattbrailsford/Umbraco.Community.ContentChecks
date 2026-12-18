// SF2 — Re-check a value without side effects
using NUnit.Framework;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// Re-checking a trial value in memory: <c>IContentCheckResolutionService</c>'s override overload
/// and <c>ContentCheckRunRequest.IsTrial</c>, resolved from DI on the booted test site, and the
/// re-check inside <c>IContentCheckSuggestionService</c>. Pending until T1, T2, T3 and T6.
/// </summary>
/// <remarks>
/// <c>ContentCheckValueOverride</c>, the resolution overload and <c>IsTrial</c> don't exist yet, so
/// each spec keeps its act and assert as a comment and fails as pending.
/// </remarks>
public class ReCheckingAValueWithoutSideEffectsTests
{
    // ---------------------------------------------------------------- Happy path

    // AC1 (T2)
    [TestFixture]
    public class GivenAnEmptySearchDescriptionThatFails : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T2: a saved page whose Search description is empty, with a search-appearance check whose
            // "Add a search description" criterion fails on the saved value.
        }

        [Test]
        [Ignore("Pending")]
        public void ThatCheckPassesWithA136CharacterValue()
        {
            // var targets = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("metaDescription", null, null, new string('a', 136)));
            // var result = await run the search-appearance check on targets with IsTrial = true;
            // Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Pass));
            Assert.Fail("Pending: a top-level override value passes the check it fixes");
        }
    }

    // AC2 (T2)
    [TestFixture]
    public class GivenAnEmptyFaqAnswerTwoBlocksDeep : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T2: a page with Content Rows > FAQ > FAQ item whose answer is empty, and a required "answer"
            // check on the FAQ item type's policy.
        }

        [Test]
        [Ignore("Pending")]
        public void TheFaqItemsRequiredAnswerCheckPassesForThatBlock()
        {
            // var targets = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("contentRows", null, null, contentRowsWithAnAnswer));
            // var result = run the FAQ item target's required check with IsTrial = true;
            // Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Pass));
            Assert.Fail("Pending: a top-level Content Rows override reaches the cascaded block snapshot");
        }
    }

    // AC3 (T2)
    [TestFixture]
    public class GivenACheckThatReturnsNotApplicableForTheNewValue : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T2/T6: a field with a check that returns NotApplicable for the override value (for example
            // a fake check registered in CustomTestSetup).
        }

        [Test]
        [Ignore("Pending")]
        public void ThatCheckCountsAsPassing()
        {
            // var outcome = suggestion re-check of the value;
            // Assert.That(outcome.StillOpen, Is.Empty);
            Assert.Fail("Pending: NotApplicable counts as passing on a re-check");
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC4 (T3/T6)
    [TestFixture]
    public class GivenATextboxWithAMaxLengthOf60 : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T3: a Textbox data type with maxLength 60 on the field, read by ContentCheckFieldLocator
            // through IPropertyEditorSchemaService; a fake writer returns a 61-character value.
        }

        [Test]
        [Ignore("Pending")]
        public void A61CharacterValueCountsAsFailing()
        {
            // var outcome = await SuggestionService.SuggestAsync(...);
            // Assert.That(outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NoPassingValue));
            Assert.Fail("Pending: a value over the data type's maxLength counts as failing");
        }
    }

    // AC5 (T6)
    [TestFixture]
    public class GivenARichTextFieldHoldingOneEmbeddedBlock : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T6: a Rich Text field whose value holds one umb-rte-block; a fake writer returns a value
            // without that block.
        }

        [Test]
        [Ignore("Pending")]
        public void AValueWithoutThatBlockCountsAsFailing()
        {
            // var outcome = await SuggestionService.SuggestAsync(...);
            // Assert.That(outcome.Status, Is.EqualTo(ContentCheckSuggestionStatus.NoPassingValue));
            Assert.Fail("Pending: a rich text value that drops a block counts as failing");
        }
    }

    // AC6 (T2)
    [TestFixture]
    public class GivenAnyReCheck : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T2: a saved page with stored results; keep a copy of the stored results before the re-check.
        }

        [Test]
        [Ignore("Pending")]
        public void TheStoredResultsForThePageAreUnchanged()
        {
            // re-check the page with an override and IsTrial = true;
            // Assert.That(await storedResultsFor(Page.Key), Is.EqualTo(storedBefore));
            Assert.Fail("Pending: a re-check stores no results");
        }
    }

    // AC7 (T2)
    [TestFixture]
    public class GivenAValueThatWasReCheckedOnce : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T2: re-check a field once with a passing value.
        }

        [Test]
        [Ignore("Pending")]
        public void ADifferentValueRunsTheCheckAgain()
        {
            // re-check the same field with a failing value;
            // Assert.That(secondResult.Status, Is.EqualTo(ContentCheckStatus.Fail));
            Assert.Fail("Pending: a re-check never returns a cached verdict");
        }
    }

    // AC8 (T1)
    [TestFixture]
    public class GivenATrialRun : SuggestionScenario
    {
        private static int _received;

        protected override void CustomTestSetup(IUmbracoBuilder builder)
        {
            base.CustomTestSetup(builder);
            builder.AddNotificationHandler<ContentCheckReportCompletedNotification, CountingHandler>();
        }

        [SetUp]
        public async Task SetUp()
        {
            _received = 0;
            await CreatePageAsync("A title", RequiredProperty("title"));
        }

        [Test]
        public async Task ContentCheckReportCompletedNotificationIsNotPublished()
        {
            await RunPageAsync(isTrial: true);

            Assert.That(_received, Is.Zero);
        }

        [Test]
        public async Task ANonTrialRunDoesPublishIt()
        {
            await RunPageAsync(isTrial: false);

            Assert.That(_received, Is.EqualTo(1));
        }

        private async Task RunPageAsync(bool isTrial)
        {
            var targets = await GetRequiredService<IContentCheckResolutionService>().ResolveAsync(Page);
            var root = targets[0];

            await GetRequiredService<IContentCheckRunner>().RunAsync(
                new ContentCheckRunRequest
                {
                    Content = root.Snapshot,
                    Checks = root.PolicyMatches.SelectMany(m => m.Checks).ToList(),
                    IsTrial = isTrial,
                },
                CancellationToken.None);
        }

        private sealed class CountingHandler : INotificationHandler<ContentCheckReportCompletedNotification>
        {
            public void Handle(ContentCheckReportCompletedNotification notification) => Interlocked.Increment(ref _received);
        }
    }

    // AC9 (T6)
    [TestFixture]
    public class GivenAnImageAltTextProblemOnTheField : SuggestionScenario
    {
        [SetUp]
        public void SetUp()
        {
            // T6: a Rich Text field with a stored failing images (alt text) result, a page-HTML check.
        }

        [Test]
        [Ignore("Pending")]
        public void ThatProblemIsListedAsNotReChecked()
        {
            // var outcome = await SuggestionService.SuggestAsync(...);
            // Assert.That(outcome.NotReChecked, Is.EqualTo(new[] { altTextInstruction }));
            Assert.Fail("Pending: a page-HTML problem is listed as not re-checked instead of being run");
        }
    }
}
