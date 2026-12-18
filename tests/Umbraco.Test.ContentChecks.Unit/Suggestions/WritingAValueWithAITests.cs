// SF4 — Write a value with AI
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.AI.Suggestions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// <c>AIContentCheckSuggestionWriter</c> and <c>SuggestionPromptBuilder</c>, built with their real
/// collaborators and Moq for Umbraco.AI's <c>IAIChatService</c>, <c>IAIProfileService</c> and
/// <c>IAIPropertyValueDispatcher</c>. T8 specs (AC1, AC2, AC9, AC10) run against <c>SuggestionProfileResolver</c>, which the writer uses for
/// <c>IsAvailableAsync</c> and the chat call's profile; the prompt specs (AC6 and the prompt rules) run against <c>SuggestionPromptBuilder</c>; the rest are pending until T10 and T11.
/// </summary>
/// <remarks>
/// The writer is the entry point here: the integration test project doesn't reference the AI
/// project, and T12 checks the DI wiring on the demo site. The writer doesn't exist yet, so each of their specs keeps its act and assert as a
/// comment and fails as pending.
/// </remarks>
public class WritingAValueWithAITests
{
    // ---------------------------------------------------------------- Happy path

    // AC1 (T8)
    [TestFixture]
    public class GivenAConfiguredChatProfile
    {
        private Attempt<string?> _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("content-suggestions", AICapability.Chat));
            _resolved = await SuggestionProfiles.Resolver(profiles, "content-suggestions", new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void TheChatCallUsesThatProfile()
            => Assert.That(_resolved.Result, Is.EqualTo("content-suggestions"));
    }

    // AC2 (T8)
    [TestFixture]
    public class GivenNoProfileSetting
    {
        private Attempt<string?> _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("the-default", AICapability.Chat));
            profiles.Setup(p => p.HasDefaultProfileAsync(AICapability.Chat, It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            _resolved = await SuggestionProfiles.Resolver(profiles, null, new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void TheChatCallIsMadeWithoutAProfile()
            => Assert.That((_resolved.Success, _resolved.Result), Is.EqualTo((true, (string?)null)));
    }

    // No profile setting and no default chat profile either
    [TestFixture]
    public class GivenNoProfileSettingAndNoDefaultChatProfile
    {
        private Attempt<string?> _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With();
            profiles.Setup(p => p.HasDefaultProfileAsync(AICapability.Chat, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            _resolved = await SuggestionProfiles.Resolver(profiles, null, new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.Success, Is.False);
    }

    // A profile alias that doesn't exist
    [TestFixture]
    public class GivenAProfileThatDoesNotExist
    {
        private Attempt<string?> _resolved;
        private Mock<ILogger<SuggestionProfileResolver>> _logger = null!;

        [SetUp]
        public async Task SetUp()
        {
            _logger = new Mock<ILogger<SuggestionProfileResolver>>();
            _resolved = await SuggestionProfiles.Resolver(SuggestionProfiles.With(), "missing", _logger)
                .ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.Success, Is.False);

        [Test]
        public void AWarningNamingTheProfileIsLogged()
            => SuggestionProfiles.VerifyWarning(_logger, "missing");
    }

    // AC3 (T10)
    [TestFixture]
    public class GivenAnyWrite
    {
        [SetUp]
        public void SetUp()
        {
            // T10: IAIChatService captures the AIChatBuilder and answers a readable SuggestionReply.
        }

        [Test]
        [Ignore("Pending")]
        public void TheCallUsesTheContentCheckSuggestFixAlias()
        {
            // await writer.WriteAsync(request, CancellationToken.None);
            // Assert.That(capturedAlias, Is.EqualTo("content-check-suggest-fix"));
            Assert.Fail("Pending: the chat call has its own feature alias");
        }
    }

    // AC4 (T10)
    [TestFixture]
    public class GivenAStructuredReplyWithAValue
    {
        [SetUp]
        public void SetUp()
        {
            // T10: IAIChatService answers { "value": "Plan, run and measure…", "declined": false } for a
            // Textbox field.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResultValueIsTheRepliedValue()
        {
            // var result = await writer.WriteAsync(textboxRequest, CancellationToken.None);
            // Assert.That(result.Value, Is.EqualTo("Plan, run and measure…"));
            Assert.Fail("Pending: the reply is read as a structured value");
        }
    }

    // AC5 (T10)
    [TestFixture]
    public class GivenARichTextFieldWithOneEmbeddedBlockAndAPlainHtmlReply
    {
        [SetUp]
        public void SetUp()
        {
            // T10: a Rich Text request whose current value is { markup, blocks } with one block; the reply
            // is plain HTML markup that keeps the block's tag.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResultKeepsThatBlock()
        {
            // var result = await writer.WriteAsync(richTextRequest, CancellationToken.None);
            // Assert.That(BlocksOf(result.Value).ContentData, Has.Count.EqualTo(1));
            Assert.Fail("Pending: a rich text result is { markup, blocks } with the block kept");
        }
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

    // Rich Text siblings arrive as JSON
    [TestFixture]
    public class GivenARichTextSiblingField
    {
        private SuggestionPrompt _prompt = null!;

        [SetUp]
        public void SetUp()
        {
            var others = new List<KeyValuePair<string, string>>
            {
                new("Intro", "{\"markup\":\"<p>Hello <strong>world</strong></p>\",\"blocks\":{}}"),
            };
            _prompt = new SuggestionPromptBuilder().Build(SuggestionPrompts.Request(otherFields: others));
        }

        [Test]
        public void ThePromptHoldsItsTextWithoutMarkupOrJson()
            => Assert.That(SuggestionPrompts.PageTextOf(_prompt.UserMessage), Is.EqualTo("- Intro: Hello world"));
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
        [SetUp]
        public void SetUp()
        {
            // T10: IAIChatService answers { "declined": true, "reason": "who said the quote" }.
        }

        [Test]
        [Ignore("Pending")]
        public void TheOutcomeIsDeclinedWithTheReason()
        {
            // var result = await writer.WriteAsync(request, CancellationToken.None);
            // Assert.That((result.Declined, result.Reason), Is.EqualTo((true, "who said the quote")));
            Assert.Fail("Pending: the model may decline and say what is missing");
        }
    }

    // AC8 (T11)
    [TestFixture]
    public class GivenATopLevelContentRowsValueAndAPathToAnFaqAnswer
    {
        [SetUp]
        public void SetUp()
        {
            // T11: a two-level Block List value (Content Rows > FAQ > FAQ item) and a path
            // [("contentRows", faqKey), ("items", itemKey)] to "answer"; IAIPropertyValueDispatcher
            // places the value (real dispatcher if it can be built here, else a fake that applies
            // SetValue at the path).
        }

        [Test]
        [Ignore("Pending")]
        public void TheReturnedTopLevelValueHoldsTheNewAnswerInThatBlock()
        {
            // var placed = await writer.PlaceAsync(page, rootValue, path, "answer", "Yes, any time.", CancellationToken.None);
            // Assert.That(AnswerIn(placed, itemKey), Is.EqualTo("Yes, any time."));
            Assert.Fail("Pending: PlaceAsync puts the value in the nested block of the top-level value");
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC9 (T8)
    [TestFixture]
    public class GivenAProfileWhoseCapabilityIsDecisionWhenCheckingAvailability
    {
        private Attempt<string?> _resolved;

        [SetUp]
        public async Task SetUp()
        {
            var profiles = SuggestionProfiles.With(SuggestionProfiles.Profile("decider", AICapability.Decision));
            _resolved = await SuggestionProfiles.Resolver(profiles, "decider", new Mock<ILogger<SuggestionProfileResolver>>())
                .ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void SuggestionsAreOff()
            => Assert.That(_resolved.Success, Is.False);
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
            await SuggestionProfiles.Resolver(profiles, "decider", _logger).ResolveProfileAliasAsync(CancellationToken.None);
        }

        [Test]
        public void AWarningNamingTheProfileIsLogged()
            => SuggestionProfiles.VerifyWarning(_logger, "decider");
    }

    // AC11 (T10)
    [TestFixture]
    public class GivenTheProviderThrowsRateLimited
    {
        [SetUp]
        public void SetUp()
        {
            // T10: IAIChatService throws AIProviderException with category RateLimited.
        }

        [Test]
        [Ignore("Pending")]
        public void TheFailureCarriesCategoryRateLimited()
        {
            // var result = await writer.WriteAsync(request, CancellationToken.None);
            // Assert.That(result.FailureCategory, Is.EqualTo(AIProviderErrorCategory.RateLimited));
            Assert.Fail("Pending: provider errors keep their category");
        }
    }
}
