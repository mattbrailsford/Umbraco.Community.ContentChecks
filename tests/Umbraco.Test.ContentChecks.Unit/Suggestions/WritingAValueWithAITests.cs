// SF4 — Write a value with AI
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.Guardrails.Evaluators;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.AI.Suggestions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// <c>AIContentCheckSuggestionWriter</c>, <c>SuggestionProfileResolver</c> and <c>SuggestionPromptBuilder</c>,
/// built with their real collaborators (the placement specs use Umbraco.AI's real property value
/// dispatcher) and Moq for <c>IAIChatService</c> and <c>IAIProfileService</c>.
/// </summary>
/// <remarks>
/// The writer is the entry point here: the integration test project doesn't reference the AI
/// project, and the demo site checks the DI wiring.
/// </remarks>
public class WritingAValueWithAITests
{
    // ---------------------------------------------------------------- Happy path

    // AC1 (T8)
    [TestFixture]
    public class GivenAConfiguredChatProfile
    {
        private SuggestionProfileChoice _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("content-suggestions", AICapability.Chat));
            _resolved = await SuggestionProfiles.Resolver(profiles, "content-suggestions", new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void TheChatCallUsesThatProfile()
            => Assert.That(_resolved.Alias, Is.EqualTo("content-suggestions"));
    }

    // AC2 (T8)
    [TestFixture]
    public class GivenNoProfileSetting
    {
        private SuggestionProfileChoice _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("the-default", AICapability.Chat));
            profiles.Setup(p => p.HasDefaultProfileAsync(AICapability.Chat, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            _resolved = await SuggestionProfiles.Resolver(profiles, null, new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void TheChatCallIsMadeWithoutAProfile()
            => Assert.That((_resolved.IsAvailable, _resolved.Alias), Is.EqualTo((true, (string?)null)));
    }

    // No profile setting and no default chat profile either
    [TestFixture]
    public class GivenNoProfileSettingAndNoDefaultChatProfile
    {
        private SuggestionProfileChoice _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With();
            profiles.Setup(p => p.HasDefaultProfileAsync(AICapability.Chat, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            _resolved = await SuggestionProfiles.Resolver(profiles, null, new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.IsAvailable, Is.False);
    }

    // A profile alias that doesn't exist
    [TestFixture]
    public class GivenAProfileThatDoesNotExist
    {
        private SuggestionProfileChoice _resolved;
        private Mock<ILogger<SuggestionProfileResolver>> _logger = null!;

        [SetUp]
        public async Task SetUp()
        {
            _logger = new Mock<ILogger<SuggestionProfileResolver>>();
            _resolved = await SuggestionProfiles.Resolver(SuggestionProfiles.With(), "missing", _logger)
                .ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.IsAvailable, Is.False);

        [Test]
        public void AWarningNamingTheProfileIsLogged()
            => SuggestionProfiles.VerifyWarning(_logger, "missing");
    }

    // AC3 (T10)
    [TestFixture]
    public class GivenAnyWrite
    {
        private SuggestionWriters _writers = null!;

        [SetUp]
        public async Task SetUp()
        {
            _writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"New\",\"declined\":false}");
            await _writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
        }

        [Test]
        public void TheCallUsesTheContentCheckSuggestFixAlias()
            => Assert.That(_writers.AliasOfCall, Is.EqualTo("content-check-suggest-fix"));

        [Test]
        public void TheCallAsksForAJsonReplyShapedLikeTheSuggestionReply()
        {
            var format = ((AIOutputSchema)_writers.OutputSchemaOfCall!).ResponseFormat as ChatResponseFormatJson;
            var schema = format?.Schema?.GetRawText();
            Assert.That(schema, Does.Contain("\"value\"").And.Contain("\"declined\"").And.Contain("\"reason\""));
        }
    }

    // AC1 (writer level)
    [TestFixture]
    public class GivenAConfiguredChatProfileWhenWriting
    {
        [Test]
        public async Task TheChatCallCarriesThatProfile()
        {
            var writers = SuggestionWriters.WithProfile("content-suggestions").Replying("{\"value\":\"New\",\"declined\":false}");
            await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That(writers.ProfileAliasOfCall, Is.EqualTo("content-suggestions"));
        }
    }

    // AC2 (writer level)
    [TestFixture]
    public class GivenNoProfileSettingWhenWriting
    {
        [Test]
        public async Task TheChatCallCarriesNoProfile()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"New\",\"declined\":false}");
            await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((writers.ProfileAliasOfCall, writers.ProfileIdOfCall), Is.EqualTo(((string?)null, (Guid?)null)));
        }
    }

    // The writer is off with no chat profile
    [TestFixture]
    public class GivenNoChatProfileWhenCheckingAvailability
    {
        [Test]
        public async Task TheWriterIsNotAvailable()
            => Assert.That(await SuggestionWriters.WithoutAnyProfile().Writer.IsAvailableAsync(CancellationToken.None), Is.False);

        [Test]
        public async Task TheWriterIsAvailableWithADefaultProfile()
            => Assert.That(await SuggestionWriters.WithDefaultProfile().Writer.IsAvailableAsync(CancellationToken.None), Is.True);
    }

    // AC4 (T10)
    [TestFixture]
    public class GivenAStructuredReplyWithAValue
    {
        [Test]
        public async Task TheResultValueIsTheRepliedValue()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"Plan, run and measure…\",\"declined\":false}");
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((result.Status, result.Value), Is.EqualTo((ContentCheckSuggestionWriteStatus.Written, "Plan, run and measure…")));
        }
    }

    // AC5 (T10)
    [TestFixture]
    public class GivenARichTextFieldWithOneEmbeddedBlockAndAPlainHtmlReply
    {
        private const string BlockKey = "6f1c1f0e-0a53-4c07-9d5b-2f3a3f6a1b11";
        private ContentCheckSuggestionWriteResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            var stored = "{\"markup\":\"<p>Old</p><umb-rte-block data-content-key=\\\"" + BlockKey + "\\\"></umb-rte-block>\","
                + "\"blocks\":{\"layout\":{\"Umbraco.RichText\":[{\"contentKey\":\"" + BlockKey + "\"}]},"
                + "\"contentData\":[{\"key\":\"" + BlockKey + "\",\"contentTypeKey\":\"" + Guid.NewGuid() + "\",\"values\":[]}],"
                + "\"settingsData\":[],\"expose\":[]}}";
            var reply = new System.Text.Json.Nodes.JsonObject
            {
                ["value"] = "<p>New</p><umb-rte-block data-content-key=\"" + BlockKey + "\"></umb-rte-block>",
                ["declined"] = false,
            };
            var request = SuggestionPrompts.Request(editorAlias: "Umbraco.RichText", value: stored);
            _result = await SuggestionWriters.WithDefaultProfile().Replying(reply.ToJsonString()).Writer
                .WriteAsync(request, CancellationToken.None);
        }

        [Test]
        public void TheResultKeepsThatBlock()
            => Assert.That(
                System.Text.Json.Nodes.JsonNode.Parse(_result.Value!)!["blocks"]!["contentData"]!.AsArray(),
                Has.Count.EqualTo(1));

        [Test]
        public void TheResultHasTheNewMarkup()
            => Assert.That(
                System.Text.Json.Nodes.JsonNode.Parse(_result.Value!)!["markup"]!.GetValue<string>(),
                Does.StartWith("<p>New</p>"));
    }

    // AC6 (T9)
    [TestFixture]
    public class GivenOtherTextFieldsHolding20000Characters
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
        {
            var others = Enumerable.Range(0, 20)
                .Select(i => new KeyValuePair<string, string>($"Field {i}", new string('x', 1000)))
                .ToList();
            _prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request(otherFields: others));
        }

        [Test]
        public void ThePageTextInThePromptIsAtMost4000Characters()
            => Assert.That(SuggestionPrompts.PageTextOf(_prompt.UserMessage).Length, Is.LessThanOrEqualTo(4000));

        [Test]
        public void ThePageTextIsNotEmpty()
            => Assert.That(SuggestionPrompts.PageTextOf(_prompt.UserMessage).Length, Is.GreaterThan(3000));
    }

    // SF4 prompt: problems
    [TestFixture]
    public class GivenTwoProblems
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
            => _prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request());

        [Test]
        public void TheUserMessageListsThemInOrder()
            => Assert.That(
                _prompt.UserMessage.IndexOf("Too long", StringComparison.Ordinal),
                Is.LessThan(_prompt.UserMessage.IndexOf("No call to action", StringComparison.Ordinal)).And.GreaterThanOrEqualTo(0));

        [Test]
        public void TheSystemMessageAsksToFixThemInOrder()
            => Assert.That(_prompt.SystemMessage, Does.Contain("in the order they are listed"));

        [Test]
        public void TheUserMessageCarriesThePageName()
            => Assert.That(_prompt.UserMessage, Does.Contain("Page: Home"));

        [Test]
        public void TheUserMessageCarriesTheFieldName()
            => Assert.That(_prompt.UserMessage, Does.Contain("Field: Meta description"));

        [Test]
        public void TheUserMessageCarriesTheCurrentValue()
            => Assert.That(_prompt.UserMessage, Does.Contain("Old value"));

        [Test]
        public void TheUserMessageCarriesTheCharacterLimit()
            => Assert.That(_prompt.UserMessage, Does.Contain("At most 160 characters"));

        [Test]
        public void TheSystemMessageScopesTheReplyToTheValueField()
            => Assert.That(_prompt.SystemMessage, Does.Not.Contain("Reply with the new value only"));
    }

    // A plain text sibling keeps its angle brackets
    [TestFixture]
    public class GivenAPlainTextSiblingFieldWithAngleBrackets
    {
        [Test]
        public void ThePromptKeepsTheBrackets()
        {
            var others = new List<KeyValuePair<string, string>> { new("Note", "Use <brand> here") };
            var prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request(otherFields: others));
            Assert.That(SuggestionPrompts.PageTextOf(prompt.UserMessage), Is.EqualTo("- Note: Use <brand> here"));
        }
    }

    // A check that carries what it requires (a rubric) has that sent to the model with its problem
    [TestFixture]
    public class GivenAProblemFromACheckThatCarriesARubric
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
        {
            var request = SuggestionPrompts.Request() with
            {
                Problems =
                [
                    new ContentCheckSuggestionProblem("Rewrite this to meet the rubric below.", RequirementLevel.Mandatory, "Starts\nwith a verb.   Under six words."),
                    new ContentCheckSuggestionProblem("Too long", RequirementLevel.Recommended),
                ],
            };
            _prompt = new SuggestionPromptBuilder().Build(request);
        }

        [Test]
        public void TheRubricIsInThePromptUnderItsProblem()
            => Assert.That(_prompt.UserMessage, Does.Contain("1. [Mandatory] Rewrite this to meet the rubric below.\n   What the check requires: Starts with a verb. Under six words.\n2. [Recommended] Too long"));
    }

    [TestFixture]
    public class GivenAProblemWithoutGuidance
    {
        [Test]
        public void ThePromptHasNoWhatTheCheckRequiresLine()
            => Assert.That(new SuggestionPromptBuilder().Build(SuggestionPrompts.Request()).UserMessage, Does.Not.Contain("What the check requires"));
    }

    // SF4 prompt: earlier values
    [TestFixture]
    public class GivenAnEarlierSuggestion
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
            => _prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request(earlier: ["The earlier try"]));

        [Test]
        public void TheUserMessageHoldsItAsOneNotToRepeat()
            => Assert.That(_prompt.UserMessage, Does.Contain("Do not repeat them:").And.Contain("- The earlier try"));

        [Test]
        public void TheSystemMessageSaysNotToRepeatEarlierValues()
            => Assert.That(_prompt.SystemMessage, Does.Contain("Do not repeat any of the earlier values"));
    }

    // SF4 prompt: no earlier values
    [TestFixture]
    public class GivenNoEarlierSuggestion
    {
        [Test]
        public void TheUserMessageHasNoEarlierValuesSection()
            => Assert.That(new SuggestionPromptBuilder().Build(SuggestionPrompts.Request()).UserMessage, Does.Not.Contain("Earlier values"));
    }

    // SF4 prompt: the no-invent rule and rich text
    [TestFixture]
    public class GivenAnyPrompt
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
            => _prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request());

        [Test]
        public void TheSystemMessageForbidsInventingNamesNumbersDatesPricesAndQuotes()
            => Assert.That(_prompt.SystemMessage, Does.Contain("Never invent names, numbers, dates, prices or quotes").And.Contain("\"declined\" to true").And.Contain("what is missing"));

        [Test]
        public void TheSystemMessageAsksToKeepLinksImagesAndBlocksInRichText()
            => Assert.That(_prompt.SystemMessage, Does.Contain("Keep the existing links, images and blocks"));
    }

    // SF4 prompt: rich text current value
    [TestFixture]
    public class GivenARichTextField
    {
        [Test]
        public void TheCurrentValueIsItsMarkup()
        {
            var request = SuggestionPrompts.Request(editorAlias: "Umbraco.RichText", value: "{\"markup\":\"<p>Hi <a href=\\\"/x\\\">there</a></p>\",\"blocks\":{}}");
            Assert.That(new SuggestionPromptBuilder().Build(request).UserMessage, Does.Contain("<p>Hi <a href=\"/x\">there</a></p>"));
        }
    }

    // AC7 (T10)
    [TestFixture]
    public class GivenADeclinedReply
    {
        [Test]
        public async Task TheOutcomeIsDeclinedWithTheReason()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"\",\"declined\":true,\"reason\":\"who said the quote\"}");
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((result.Declined, result.Reason), Is.EqualTo((true, "who said the quote")));
        }
    }

    // AC8 (T11)
    [TestFixture]
    public class GivenATopLevelContentRowsValueAndAPathToAnFaqAnswer
    {
        private readonly NestedBlockList _blocks = new();
        private string? _placed;

        [SetUp]
        public async Task SetUp()
        {
            var writer = SuggestionWriters.WithDispatcher(_blocks.Dispatcher).Writer;
            _placed = await writer.PlaceAsync(
                _blocks.Page, _blocks.RootValue, _blocks.Path, "answer", "Umbraco.TextBox", "Yes, any time.", null, null, CancellationToken.None);
        }

        [Test]
        public void TheReturnedTopLevelValueHoldsTheNewAnswerInThatBlock()
            => Assert.That(_blocks.AnswerIn(_placed), Is.EqualTo("Yes, any time."));

        [Test]
        public void TheOtherItemKeepsItsAnswer()
            => Assert.That(_blocks.OtherAnswerIn(_placed), Is.EqualTo("Ask us."));
    }

    // AC8 (T11): a path the dispatcher can't follow
    [TestFixture]
    public class GivenAPathToABlockThatIsNotInTheValue
    {
        [Test]
        public async Task NoValueIsReturned()
        {
            var blocks = new NestedBlockList();
            var path = new[] { blocks.Path[0], new ContentCheckLocationStep { PropertyAlias = "items", ElementKey = Guid.NewGuid() } };
            var writer = SuggestionWriters.WithDispatcher(blocks.Dispatcher).Writer;

            var placed = await writer.PlaceAsync(blocks.Page, blocks.RootValue, path, "answer", "Umbraco.TextBox", "Yes.", null, null, CancellationToken.None);

            Assert.That(placed, Is.Null);
        }
    }

    // AC8 (T11): culture and segment reach the dispatch
    [TestFixture]
    public class GivenACultureAndASegment
    {
        [Test]
        public async Task TheDispatchRequestCarriesThemAsItsVariant()
        {
            var blocks = new NestedBlockList();
            AIPropertyValueDispatchRequest? sent = null;
            var dispatcher = new Mock<IAIPropertyValueDispatcher>();
            dispatcher.Setup(d => d.DispatchAsync(It.IsAny<AIPropertyValueDispatchRequest>(), It.IsAny<CancellationToken>()))
                .Callback<AIPropertyValueDispatchRequest, CancellationToken>((r, _) => sent = r)
                .ReturnsAsync(AIPropertyValueDispatchResult.Ok(new JsonObject()));
            var writer = SuggestionWriters.WithDispatcher(dispatcher.Object).Writer;

            await writer.PlaceAsync(blocks.Page, blocks.RootValue, blocks.Path, "answer", "Umbraco.TextBox", "Yes.", "da-DK", "mobile", CancellationToken.None);

            Assert.That(sent?.Variant, Is.EqualTo(new AIVariantId("da-DK", "mobile")));
        }
    }

    // AC8 (T11): a Rich Text stored value
    [TestFixture]
    public class GivenARichTextStoredValueAndAPathToABlock
    {
        [Test]
        public async Task ItIsPlacedAsAnObjectNotAString()
        {
            var blocks = new NestedBlockList();
            var stored = "{\"markup\":\"<p>Yes.</p>\",\"blocks\":{}}";
            var writer = SuggestionWriters.WithDispatcher(blocks.Dispatcher).Writer;

            var placed = await writer.PlaceAsync(blocks.Page, blocks.RootValue, blocks.Path, "answer", Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.RichText, stored, null, null, CancellationToken.None);

            Assert.That(blocks.AnswerNodeIn(placed)?["markup"]?.GetValue<string>(), Is.EqualTo("<p>Yes.</p>"));
        }
    }

    // The editor alias, not the shape of the value, says it is Rich Text
    [TestFixture]
    public class GivenATextboxValueThatLooksLikeRichTextJson
    {
        [Test]
        public async Task ItIsPlacedAsAString()
        {
            var blocks = new NestedBlockList();
            var stored = "{\"markup\":\"<p>Yes.</p>\",\"blocks\":{}}";
            var writer = SuggestionWriters.WithDispatcher(blocks.Dispatcher).Writer;

            var placed = await writer.PlaceAsync(
                blocks.Page, blocks.RootValue, blocks.Path, "answer", "Umbraco.TextBox", stored, null, null, CancellationToken.None);

            Assert.That(blocks.AnswerNodeIn(placed), Is.InstanceOf<System.Text.Json.Nodes.JsonValue>());
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC9 (T8)
    [TestFixture]
    public class GivenAProfileWhoseCapabilityIsDecisionWhenCheckingAvailability
    {
        private SuggestionProfileChoice _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("decider", AICapability.Decision));
            _resolved = await SuggestionProfiles.Resolver(profiles, "decider", new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.IsAvailable, Is.False);
    }

    // AC10 (T8)
    [TestFixture]
    public class GivenAProfileWhoseCapabilityIsDecisionWhenLogging
    {
        private Mock<ILogger<SuggestionProfileResolver>> _logger = null!;

        [SetUp]
        public async Task SetUp()
        {
            _logger = new Mock<ILogger<SuggestionProfileResolver>>();
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("decider", AICapability.Decision));
            await SuggestionProfiles.Resolver(profiles, "decider", _logger).ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void AWarningNamingTheProfileIsLogged()
            => SuggestionProfiles.VerifyWarning(_logger, "decider");
    }

    // AC11 (T10)
    [TestFixture]
    public class GivenTheProviderThrowsRateLimited
    {
        [Test]
        public async Task TheFailureCarriesCategoryRateLimited()
        {
            var result = await Failing(new AIProviderException(new AIProviderErrorInfo(AIProviderErrorCategory.RateLimited, "Slow down", null, "429 raw")));
            Assert.That(result.FailureCategory, Is.EqualTo(ContentCheckSuggestionFailureCategory.RateLimited));
        }
    }

    // Provider categories map onto the writer's five
    [TestFixture]
    public class GivenOtherProviderErrors
    {
        [TestCase(AIProviderErrorCategory.NetworkError, "Transient")]
        [TestCase(AIProviderErrorCategory.Transient, "Transient")]
        [TestCase(AIProviderErrorCategory.Authentication, "Authentication")]
        [TestCase(AIProviderErrorCategory.InvalidRequest, "Blocked")]
        [TestCase(AIProviderErrorCategory.NotFound, "Unknown")]
        [TestCase(AIProviderErrorCategory.Unknown, "Unknown")]
        public async Task TheFailureCarriesTheMappedCategory(AIProviderErrorCategory from, string to)
        {
            var result = await Failing(new AIProviderException(new AIProviderErrorInfo(from, "msg", null, "raw")));
            Assert.That(result.FailureCategory.ToString(), Is.EqualTo(to));
        }
    }

    // A guardrail blocks the call
    [TestFixture]
    public class GivenAGuardrailBlocksTheCall
    {
        [Test]
        public async Task TheFailureIsBlocked()
        {
            var result = await Failing(new AIGuardrailBlockedException(new AIGuardrailEvaluationResult { Action = AIGuardrailAction.Block, Phase = AIGuardrailPhase.PostGenerate, RuleResults = [] }));
            Assert.That(result.FailureCategory, Is.EqualTo(ContentCheckSuggestionFailureCategory.Blocked));
        }
    }

    // The provider's content filter stops the reply
    [TestFixture]
    public class GivenAContentFilteredReply
    {
        [Test]
        public async Task TheFailureIsUnknown()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"New\",\"declined\":false}", ChatFinishReason.ContentFilter);
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((result.Status, result.FailureCategory), Is.EqualTo((ContentCheckSuggestionWriteStatus.Failed, ContentCheckSuggestionFailureCategory.Unknown)));
        }
    }

    // The reply is not the agreed shape
    [TestFixture]
    public class GivenAnUnreadableReply
    {
        [Test]
        public async Task TheFailureIsUnknown()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("Sure! Here you go.");
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((result.Status, result.FailureCategory), Is.EqualTo((ContentCheckSuggestionWriteStatus.Failed, ContentCheckSuggestionFailureCategory.Unknown)));
        }
    }

    // The caller cancels
    [TestFixture]
    public class GivenTheCallIsCancelled
    {
        [Test]
        public void TheCancellationPropagates()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Throwing(new OperationCanceledException());
            Assert.ThrowsAsync<OperationCanceledException>(
                () => writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None));
        }
    }

    // Cancelled provider errors are retryable for the editor
    [TestFixture]
    public class GivenTheProviderReportsCancelled
    {
        [Test]
        public async Task TheFailureIsTransient()
        {
            var result = await Failing(new AIProviderException(new AIProviderErrorInfo(AIProviderErrorCategory.Cancelled, "msg", null, "raw")));
            Assert.That(result.FailureCategory, Is.EqualTo(ContentCheckSuggestionFailureCategory.Transient));
        }
    }

    // No chat profile at write time
    [TestFixture]
    public class GivenNoChatProfileWhenWriting
    {
        [Test]
        public async Task TheFailureIsUnknownAndTheChatServiceIsNotCalled()
        {
            var writers = SuggestionWriters.WithoutAnyProfile().Replying("{\"value\":\"New\",\"declined\":false}");
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That(
                (result.Status, result.FailureCategory, writers.ChatCalls),
                Is.EqualTo((ContentCheckSuggestionWriteStatus.Failed, ContentCheckSuggestionFailureCategory.Unknown, 0)));
        }
    }

    // A reply that neither holds a value nor declines
    [TestFixture]
    public class GivenAnEmptyReply
    {
        [Test]
        public async Task TheFailureIsUnknown()
        {
            var writers = SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"  \",\"declined\":false}");
            var result = await writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
            Assert.That((result.Status, result.FailureCategory), Is.EqualTo((ContentCheckSuggestionWriteStatus.Failed, ContentCheckSuggestionFailureCategory.Unknown)));
        }
    }

    // Rich Text whose stored value is not JSON, or is not there
    [TestFixture]
    public class GivenARichTextFieldWhoseValueIsNotJson
    {
        [Test]
        public async Task TheReplyIsStillWrappedIntoAValue()
        {
            var request = SuggestionPrompts.Request(editorAlias: "Umbraco.RichText", value: "<p>Plain old html</p>");
            var result = await SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"<p>New</p>\",\"declined\":false}").Writer
                .WriteAsync(request, CancellationToken.None);
            Assert.That(
                System.Text.Json.Nodes.JsonNode.Parse(result.Value!)!["markup"]!.GetValue<string>(),
                Does.StartWith("<p>New</p>"));
        }
    }

    [TestFixture]
    public class GivenARichTextFieldWithNoValue
    {
        [Test]
        public async Task TheReplyIsStillWrappedIntoAValue()
        {
            var request = SuggestionPrompts.Request(editorAlias: "Umbraco.RichText", value: null!);
            var result = await SuggestionWriters.WithDefaultProfile().Replying("{\"value\":\"<p>New</p>\",\"declined\":false}").Writer
                .WriteAsync(request, CancellationToken.None);
            Assert.That(
                System.Text.Json.Nodes.JsonNode.Parse(result.Value!)!["markup"]!.GetValue<string>(),
                Does.StartWith("<p>New</p>"));
        }
    }

    // An unreadable reply is retried once, inside the one write
    [TestFixture]
    public class GivenTheFirstReplyIsUnreadableAndTheSecondIsGood
    {
        private SuggestionWriters _writers = null!;
        private ContentCheckSuggestionWriteResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            _writers = SuggestionWriters.WithDefaultProfile().ReplyingInTurn("Sure! Here you go.", "{\"value\":\"New\",\"declined\":false}");
            _result = await _writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
        }

        [Test]
        public void TheResultIsTheGoodValue()
            => Assert.That((_result.Status, _result.Value), Is.EqualTo((ContentCheckSuggestionWriteStatus.Written, "New")));

        [Test]
        public void TheChatServiceWasCalledTwice()
            => Assert.That(_writers.ChatCalls, Is.EqualTo(2));
    }

    [TestFixture]
    public class GivenTwoUnreadableReplies
    {
        private SuggestionWriters _writers = null!;
        private ContentCheckSuggestionWriteResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            _writers = SuggestionWriters.WithDefaultProfile().ReplyingInTurn("Sure! Here you go.", "Here is another go.");
            _result = await _writers.Writer.WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
        }

        [Test]
        public void TheFailureIsUnknown()
            => Assert.That((_result.Status, _result.FailureCategory), Is.EqualTo((ContentCheckSuggestionWriteStatus.Failed, ContentCheckSuggestionFailureCategory.Unknown)));

        [Test]
        public void TheChatServiceWasCalledOnlyTwice()
            => Assert.That(_writers.ChatCalls, Is.EqualTo(2));
    }

    // The profile answer is kept for a minute
    [TestFixture]
    public class GivenAMissingProfileAskedForTwiceInAMinute
    {
        private Mock<IAIProfileService> _profiles = null!;
        private Mock<ILogger<SuggestionProfileResolver>> _logger = null!;
        private ManualTimeProvider _clock = null!;
        private SuggestionProfileResolver _resolver = null!;

        [SetUp]
        public async Task SetUp()
        {
            _profiles = SuggestionProfiles.With();
            _logger = new Mock<ILogger<SuggestionProfileResolver>>();
            _clock = new ManualTimeProvider();
            _resolver = SuggestionProfiles.Resolver(_profiles, "missing", _logger, _clock);
            await _resolver.ResolveProfileAsync(CancellationToken.None);
            _clock.Advance(TimeSpan.FromSeconds(30));
            await _resolver.ResolveProfileAsync(CancellationToken.None);
        }

        [Test]
        public void TheProfileIsLookedUpOnce()
            => _profiles.Verify(p => p.GetProfileByAliasAsync("missing", It.IsAny<CancellationToken>()), Times.Once);

        [Test]
        public void TheWarningIsLoggedOnce()
            => SuggestionProfiles.VerifyWarning(_logger, "missing");

        [Test]
        public async Task AfterAMinuteTheProfileIsLookedUpAgainButNotWarnedAboutAgain()
        {
            _clock.Advance(TimeSpan.FromSeconds(31));
            await _resolver.ResolveProfileAsync(CancellationToken.None);

            _profiles.Verify(p => p.GetProfileByAliasAsync("missing", It.IsAny<CancellationToken>()), Times.Exactly(2));
            SuggestionProfiles.VerifyWarning(_logger, "missing");
        }
    }

    private static async Task<ContentCheckSuggestionWriteResult> Failing(Exception exception)
        => await SuggestionWriters.WithDefaultProfile().Throwing(exception).Writer
            .WriteAsync(SuggestionPrompts.Request(), CancellationToken.None);
}
