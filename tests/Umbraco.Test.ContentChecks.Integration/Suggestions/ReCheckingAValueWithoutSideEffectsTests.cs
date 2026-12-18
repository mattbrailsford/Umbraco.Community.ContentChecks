// SF2 — Re-check a value without side effects
using System.Text.Json.Nodes;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Builders.Extensions;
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
            var targets = await ResolutionService.ResolveWithOverrideAsync(Page, new ContentCheckValueOverride("title", null, null, new string('a', 136)));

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
            var targets = await ResolutionService.ResolveWithOverrideAsync(
                Page,
                new ContentCheckValueOverride("contentRows", null, null, ContentRowsWithAnAnswer("It takes two days.")));

            var faqItem = targets.Single(t => t.Snapshot.Key == FaqItemKey);
            Assert.That((await RunTargetAsync(faqItem)).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass));
        }

        [Test]
        public async Task ThatBlocksSnapshotReportsNoContentStamp()
        {
            var targets = await ResolutionService.ResolveWithOverrideAsync(
                Page,
                new ContentCheckValueOverride("contentRows", null, null, ContentRowsWithAnAnswer("It takes two days.")));

            Assert.That(targets, Is.Not.Empty);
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
            var targets = await ResolutionService.ResolveWithOverrideAsync(Page, new ContentCheckValueOverride("title", null, null, "n/a"));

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
        private Core.Suggestions.ContentCheckSuggestionOutcome _outcome = null!;

        [SetUp]
        public async Task SetUp()
        {
            var dataType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.TextBox],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                ConfigurationData = new Dictionary<string, object> { ["maxChars"] = 60 },
                Name = "Short text",
                DatabaseType = ValueStorageType.Nvarchar,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(dataType, Constants.Security.SuperUserKey);

            var pageType = new ContentTypeBuilder()
                .WithAlias("shortPage")
                .WithName("Short page")
                .AddPropertyType()
                .WithAlias("headline")
                .WithName("Headline")
                .WithDataTypeId(dataType.Id)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            await PolicyService.SavePolicyAsync(new ContentCheckPolicy
            {
                Alias = "short-policy",
                Name = "Short policy",
                ContentTypeKey = pageType.Key,
                Checks = [RequiredProperty("headline")],
            });
            var page = new ContentBuilder().WithContentType(pageType).WithName("Short").Build();
            ContentService.Save(page);

            // Both values fix "Add a headline", and both are one character over the limit.
            var attempt = await CreateSuggestionService(ScriptedSuggestionWriter.Writing(new string('a', 61)))
                .SuggestAsync(page, "headline", [], null, null, null, [], CancellationToken.None);
            _outcome = attempt.Result;
        }

        [Test]
        public void A61CharacterValueCountsAsFailing() => Assert.That(_outcome.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.NoPassingValue));

        [Test]
        public void ThatValueIsNotReturned() => Assert.That(_outcome.Value, Is.Null);
    }

    // AC4 (the limit itself passes)
    [TestFixture]
    public class GivenATextboxWithAMaxLengthOf60AndA60CharacterValue : SuggestionScenario
    {
        [Test]
        public async Task A60CharacterValuePasses()
        {
            var dataType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.TextBox],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                ConfigurationData = new Dictionary<string, object> { ["maxChars"] = 60 },
                Name = "Short text",
                DatabaseType = ValueStorageType.Nvarchar,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(dataType, Constants.Security.SuperUserKey);
            var pageType = new ContentTypeBuilder()
                .WithAlias("shortPage")
                .WithName("Short page")
                .AddPropertyType()
                .WithAlias("headline")
                .WithName("Headline")
                .WithDataTypeId(dataType.Id)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            await PolicyService.SavePolicyAsync(new ContentCheckPolicy
            {
                Alias = "short-policy",
                Name = "Short policy",
                ContentTypeKey = pageType.Key,
                Checks = [RequiredProperty("headline")],
            });
            var page = new ContentBuilder().WithContentType(pageType).WithName("Short").Build();
            ContentService.Save(page);

            var attempt = await CreateSuggestionService(ScriptedSuggestionWriter.Writing(new string('a', 60)))
                .SuggestAsync(page, "headline", [], null, null, null, [], CancellationToken.None);

            Assert.That(attempt.Result.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.Suggested));
        }
    }

    // AC5 (T6)
    [TestFixture]
    public class GivenARichTextFieldHoldingOneEmbeddedBlock : SuggestionScenario
    {
        private static readonly Guid _blockKey = Guid.Parse("00000000-0000-0000-0000-0000000000b1");

        private string _saved = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync("A title", Contains("bodyText", "fixed"));
            _saved = RichText("<p>Hello</p>", withBlock: true);
            Page.SetValue("bodyText", _saved);
            ContentService.Save(Page);
        }

        [Test]
        public async Task AValueWithoutThatBlockCountsAsFailing()
        {
            var outcome = await SuggestAsync(RichText("<p>Hello, fixed</p>", withBlock: false));

            Assert.That(outcome.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.NoPassingValue));
        }

        [Test]
        public async Task AValueThatKeepsTheBlockPasses()
        {
            var outcome = await SuggestAsync(RichText("<p>Hello, fixed</p>", withBlock: true));

            Assert.That(outcome.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.Suggested));
        }

        [Test]
        public async Task TheValueIsReturnedInItsStoredForm()
        {
            var written = RichText("<p>Hello, fixed</p>", withBlock: true);

            var outcome = await SuggestAsync(written);

            Assert.That(outcome.Value, Is.EqualTo(written));
        }

        [Test]
        public async Task TheDisplayValueIsTheMarkupOfThatValue()
        {
            var outcome = await SuggestAsync(RichText("<p>Hello, fixed</p>", withBlock: true));

            Assert.That(outcome.DisplayValue, Does.StartWith("<p>Hello, fixed</p>").And.Contain($"data-content-key=\"{_blockKey}\""));
        }

        [Test]
        public async Task BasedOnIsTheValueNowInItsStoredForm()
        {
            var outcome = await SuggestAsync(RichText("<p>Hello, fixed</p>", withBlock: true));

            Assert.That(outcome.BasedOn, Is.EqualTo(_saved));
        }

        private async Task<Core.Suggestions.ContentCheckSuggestionOutcome> SuggestAsync(string written)
        {
            var attempt = await CreateSuggestionService(ScriptedSuggestionWriter.Writing(written))
                .SuggestAsync(Page, "bodyText", [], _saved, null, null, [], CancellationToken.None);
            return attempt.Result;
        }

        private static string RichText(string markup, bool withBlock)
        {
            var block = $"<umb-rte-block data-content-key=\"{_blockKey}\"><!--Umbraco-Block--></umb-rte-block>";
            return new JsonObject
            {
                ["markup"] = withBlock ? markup + block : markup,
                ["blocks"] = new JsonObject
                {
                    ["layout"] = new JsonObject(),
                    ["contentData"] = new JsonArray(),
                    ["settingsData"] = new JsonArray(),
                    ["expose"] = new JsonArray(),
                },
            }.ToJsonString();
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

            var targets = await ResolutionService.ResolveWithOverrideAsync(Page, new ContentCheckValueOverride("title", null, null, "A real title"));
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
            var first = await ResolutionService.ResolveWithOverrideAsync(Page, new ContentCheckValueOverride("title", null, null, "A passing value"));
            Assert.That((await RunTargetAsync(first[0])).Single().Result.Status, Is.EqualTo(ContentCheckStatus.Pass), "Setup failed: the first value should pass.");

            var second = await ResolutionService.ResolveWithOverrideAsync(Page, new ContentCheckValueOverride("title", null, null, string.Empty));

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
        private const string AltInstruction = "Add alt text to the images";

        private ScriptedSuggestionWriter _writer = null!;
        private Core.Suggestions.ContentCheckSuggestionOutcome _outcome = null!;

        [SetUp]
        public async Task SetUp()
        {
            var altCheck = new ContentCheckPolicyCheck { CheckTypeAlias = FakeImageAltTextCheck.CheckAlias, Config = new ContentCheckConfig() };
            var requiredCheck = RequiredProperty("title");
            await CreatePageAsync(string.Empty, requiredCheck, altCheck);

            // Page-HTML checks read the saved page's HTML, so their stored failing result is stored directly,
            // as Run checks would have.
            var stamp = new Core.Checks.ContentCheckSnapshot(Page).ContentStamp;
            var target = new ContentCheckTarget { PropertyAlias = "title" };
            await GetRequiredService<IContentCheckResultService>().ReplaceForContentAsync(
                Page.Key,
                null,
                null,
                [
                    Stored(requiredCheck, "Add a title", stamp, target),
                    Stored(altCheck, AltInstruction, stamp, target),
                ]);

            _writer = ScriptedSuggestionWriter.Writing("A real title");
            var attempt = await CreateSuggestionService(_writer)
                .SuggestAsync(Page, "title", [], Page.GetValue<string>("title"), null, null, [], CancellationToken.None);
            _outcome = attempt.Result;
        }

        [Test]
        public void ThatProblemIsListedAsNotReChecked() => Assert.That(_outcome.NotReChecked, Is.EqualTo(new[] { AltInstruction }));

        [Test]
        public void ItIsNotListedAsFixedOrStillOpen()
            => Assert.That(_outcome.Fixed.Concat(_outcome.StillOpen), Does.Not.Contain(AltInstruction));

        [Test]
        public void TheOtherProblemIsReCheckedAndFixed()
            => Assert.That((_outcome.Status, _outcome.Fixed), Is.EqualTo((Core.Suggestions.ContentCheckSuggestionStatus.Suggested, new[] { "Add a title" })));

        [Test]
        public void TheWriterStillHearsAboutIt()
            => Assert.That(_writer.Requests[0].Problems.Select(p => p.Instruction), Does.Contain(AltInstruction));

        private ContentCheckStoredResult Stored(ContentCheckPolicyCheck check, string instruction, string? stamp, ContentCheckTarget target)
            => new()
            {
                ContentKey = Page.Key,
                Path = [],
                CheckTypeAlias = check.CheckTypeAlias,
                CheckKey = check.Key,
                Result = new ContentCheckResult
                {
                    Status = ContentCheckStatus.Fail,
                    Message = "Failed.",
                    Instruction = instruction,
                    Targets = [target],
                },
                ContentStamp = stamp,
                RanAtUtc = DateTime.UtcNow,
            };
    }

    // AC9 (a field with only page-HTML problems)
    [TestFixture]
    public class GivenOnlyAnImageAltTextProblemOnTheField : SuggestionScenario
    {
        private const string AltInstruction = "Add alt text to the images";

        private ScriptedSuggestionWriter _writer = null!;
        private Attempt<Core.Suggestions.ContentCheckSuggestionOutcome, Core.Suggestions.ContentCheckSuggestionOperationStatus> _attempt;

        [SetUp]
        public async Task SetUp()
        {
            var altCheck = new ContentCheckPolicyCheck { CheckTypeAlias = FakeImageAltTextCheck.CheckAlias, Config = new ContentCheckConfig() };
            await CreatePageAsync("A title", altCheck);

            await GetRequiredService<IContentCheckResultService>().ReplaceForContentAsync(
                Page.Key,
                null,
                null,
                [
                    new ContentCheckStoredResult
                    {
                        ContentKey = Page.Key,
                        Path = [],
                        CheckTypeAlias = altCheck.CheckTypeAlias,
                        CheckKey = altCheck.Key,
                        Result = new ContentCheckResult
                        {
                            Status = ContentCheckStatus.Fail,
                            Message = "Failed.",
                            Instruction = AltInstruction,
                            Targets = [new ContentCheckTarget { PropertyAlias = "title" }],
                        },
                        ContentStamp = new Core.Checks.ContentCheckSnapshot(Page).ContentStamp,
                        RanAtUtc = DateTime.UtcNow,
                    },
                ]);

            _writer = ScriptedSuggestionWriter.Writing("A better title");
            _writer.Available = false;
            _attempt = await CreateSuggestionService(_writer)
                .SuggestAsync(Page, "title", [], Page.GetValue<string>("title"), null, null, [], CancellationToken.None);
        }

        [Test]
        public void TheOutcomeIsNotReCheckable()
            => Assert.That(_attempt.Result.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.NotReCheckable));

        [Test]
        public void ThePageHtmlProblemIsListedAsNotReChecked() => Assert.That(_attempt.Result.NotReChecked, Is.EqualTo(new[] { AltInstruction }));

        [Test]
        public void TheAttemptSucceeds() => Assert.That(_attempt.Success, Is.True);

        [Test]
        public void TheWriterIsNotCalled() => Assert.That(_writer.WriteCalls, Is.Zero);
    }

    // A value that doesn't land where the field is can't be judged, so it fails.
    [TestFixture]
    public class GivenAPlacedValueThatNoLongerHoldsTheField : SuggestionScenario
    {
        [SetUp]
        public async Task SetUp() => await CreateFaqPageAsync();

        [Test]
        public async Task TheValueCountsAsFailing()
        {
            var path = new[]
            {
                new ContentCheckLocationStep { PropertyAlias = "contentRows", ElementKey = Guid.Parse("00000000-0000-0000-0000-0000000000f1") },
                new ContentCheckLocationStep { PropertyAlias = "items", ElementKey = FaqItemKey },
            };

            var attempt = await CreateSuggestionService(ScriptedSuggestionWriter.WritingButPlacingAs("{}", "It takes two days."))
                .SuggestAsync(Page, "answer", path, Page.GetValue<string>("contentRows"), null, null, [], CancellationToken.None);

            Assert.That(attempt.Result.Status, Is.EqualTo(Core.Suggestions.ContentCheckSuggestionStatus.NoPassingValue));
        }
    }

    // The override snapshot reads a value like the saved one does.
    [TestFixture]
    public class GivenAnOverrideValueThatIsANumberInText : SuggestionScenario
    {
        [SetUp]
        public async Task SetUp() => await CreatePageAsync("A saved title");

        [Test]
        public void ItCanBeReadAsANumber()
        {
            var snapshot = new Core.Suggestions.ContentCheckOverriddenSnapshot(Page, new ContentCheckValueOverride("title", null, null, "42"));

            Assert.That(snapshot.GetValue<int>("title"), Is.EqualTo(42));
        }
    }
}
