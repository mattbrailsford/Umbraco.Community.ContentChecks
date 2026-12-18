// SF2 — Re-check a value without side effects
using NUnit.Framework;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Extensions;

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
        public async Task SetUp()
        {
            // The page's Textbox "title" stands in for Search description: its required-property check
            // fails on the saved empty value, as "Add a search description" does.
            await CreatePageAsync(string.Empty, RequiredProperty("title"));
        }

        [Test]
        public async Task ThatCheckFailsOnTheSavedValue()
        {
            var targets = await ResolutionService.ResolveAsync(Page);

            Assert.That((await RunTargetAsync(targets[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Fail));
        }

        [Test]
        public async Task ThatCheckPassesWithA136CharacterValue()
        {
            var targets = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("title", null, null, new string('a', 136)));

            var entries = await RunTargetAsync(targets[0]);

            Assert.That(entries.Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass));
        }
    }

    // AC2 (T2)
    [TestFixture]
    public class GivenAnEmptyFaqAnswerTwoBlocksDeep : SuggestionScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateFaqPageAsync();
        }

        [Test]
        public async Task TheFaqItemsRequiredAnswerCheckFailsOnTheSavedValue()
        {
            var targets = await ResolutionService.ResolveAsync(Page);

            var faqItem = targets.Single(t => t.Snapshot.Key == FaqItemKey);
            Assert.That((await RunTargetAsync(faqItem)).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Fail));
        }

        [Test]
        public async Task TheFaqItemsRequiredAnswerCheckPassesForThatBlock()
        {
            var targets = await ResolutionService.ResolveAsync(
                Page,
                new ContentCheckValueOverride("contentRows", null, null, ContentRowsWithAnAnswer("It takes two days.")));

            var faqItem = targets.Single(t => t.Snapshot.Key == FaqItemKey);
            Assert.That((await RunTargetAsync(faqItem)).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass));
        }

        [Test]
        public async Task ThatBlocksSnapshotReportsNoContentStamp()
        {
            var targets = await ResolutionService.ResolveAsync(
                Page,
                new ContentCheckValueOverride("contentRows", null, null, ContentRowsWithAnAnswer("It takes two days.")));

            Assert.That(targets.Select(t => t.Snapshot.ContentStamp), Is.All.Null);
        }
    }

    // AC3 (T2)
    // Only the part T2 can show: the check reports NotApplicable for the override value. Counting
    // NotApplicable as passing is the suggestion service's re-check (T6).
    [TestFixture]
    public class GivenACheckThatReturnsNotApplicableForTheNewValue : SuggestionScenario
    {
        protected override void CustomTestSetup(IUmbracoBuilder builder)
        {
            base.CustomTestSetup(builder);
            builder.ContentChecks().Add<NotApplicableForNaCheck>();
        }

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(
                "A saved title",
                new ContentCheckPolicyCheck { CheckTypeAlias = NotApplicableForNaCheck.CheckAlias });
        }

        [Test]
        public async Task TheCheckFailsOnTheSavedValue()
        {
            var targets = await ResolutionService.ResolveAsync(Page);

            Assert.That((await RunTargetAsync(targets[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Fail));
        }

        [Test]
        public async Task ThatCheckReportsNotApplicable()
        {
            var targets = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("title", null, null, "n/a"));

            Assert.That((await RunTargetAsync(targets[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
        }

        [ContentCheck(CheckAlias, "Not applicable for n/a")]
        public sealed class NotApplicableForNaCheck : PropertyContentCheckBase<NotApplicableForNaCheck.Config>
        {
            public const string CheckAlias = "test-not-applicable-for-na";

            public NotApplicableForNaCheck(IContentCheckInfrastructure infrastructure)
                : base(infrastructure)
            {
            }

            public override string Description => "Fails, unless the title is n/a.";

            protected override Task<ContentCheckResult> EvaluateAsync(ContentCheckContext context, Config config, CancellationToken cancellationToken)
                => Task.FromResult(new ContentCheckResult
                {
                    Status = context.Content.GetValue<string>("title") == "n/a" ? ContentCheckStatus.NotApplicable : ContentCheckStatus.Fail,
                    Message = "Test check.",
                });

            public sealed class Config
            {
            }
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
        private List<StoredSummary> _storedBefore = [];

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(string.Empty, RequiredProperty("title"));

            // Storing results is the Web layer's job, so the saved page's failing result is stored directly.
            var report = await EvaluationService.EvaluateAsync(Page);
            var entry = report.Entries.Single();
            await GetRequiredService<IContentCheckResultService>().ReplaceForContentAsync(
                Page.Key,
                null,
                null,
                [
                    new ContentCheckStoredResult
                    {
                        ContentKey = Page.Key,
                        Path = [],
                        CheckTypeAlias = entry.Entry.CheckTypeAlias,
                        CheckKey = entry.Entry.CheckKey,
                        Result = entry.Entry.Result,
                        ContentStamp = report.ContentStamp,
                        RanAtUtc = DateTime.UtcNow,
                    },
                ]);
            _storedBefore = await StoredAsync();
        }

        [Test]
        public async Task TheStoredResultsForThePageAreUnchanged()
        {
            Assert.That(_storedBefore, Is.Not.Empty, "Setup failed: no result was stored.");

            var targets = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("title", null, null, "A real title"));
            var entries = await RunTargetAsync(targets[0]);
            Assert.That(entries.Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass), "Setup failed: the trial value should pass.");

            Assert.That(await StoredAsync(), Is.EqualTo(_storedBefore));
        }

        private sealed record StoredSummary(Guid CheckKey, ContentCheckStatus Status, string? Stamp, DateTime RanAtUtc);

        private async Task<List<StoredSummary>> StoredAsync()
            => (await GetRequiredService<IContentCheckResultService>().GetByContentKeyAsync(Page.Key))
                .Select(r => new StoredSummary(r.CheckKey, r.Result.Status, r.ContentStamp, r.RanAtUtc))
                .ToList();
    }

    // AC7 (T2)
    [TestFixture]
    public class GivenAValueThatWasReCheckedOnce : SuggestionScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync("A saved title", RequiredProperty("title"));
        }

        [Test]
        public async Task ADifferentValueRunsTheCheckAgain()
        {
            var first = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("title", null, null, "A passing value"));
            Assert.That((await RunTargetAsync(first[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass), "Setup failed: the first value should pass.");

            var second = await ResolutionService.ResolveAsync(Page, new ContentCheckValueOverride("title", null, null, string.Empty));

            Assert.That((await RunTargetAsync(second[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Fail));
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
