// SF4 — Write a value with AI
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.AI.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// <c>AIContentCheckSuggestionWriter</c> and <c>SuggestionPromptBuilder</c>, built with their real
/// collaborators and Moq for Umbraco.AI's <c>IAIChatService</c>, <c>IAIProfileService</c> and
/// <c>IAIPropertyValueDispatcher</c>. T8 specs (AC1, AC2, AC9, AC10) run against <c>SuggestionProfileResolver</c>, which the writer uses for
/// <c>IsAvailableAsync</c> and the chat call's profile; the rest are pending until T9 to T11.
/// </summary>
/// <remarks>
/// The writer is the entry point here: the integration test project doesn't reference the AI
/// project, and T12 checks the DI wiring on the demo site. The writer, the prompt builder and
/// <c>SuggestionReply</c> don't exist yet, so each of their specs keeps its act and assert as a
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
        [SetUp]
        public void SetUp()
        {
            // T9: a ContentCheckSuggestionWriteRequest whose page context holds 20,000 characters of
            // other text fields.
        }

        [Test]
        [Ignore("Pending")]
        public void ThePageTextInThePromptIsAtMost4000Characters()
        {
            // var prompt = new SuggestionPromptBuilder().Build(request);
            // Assert.That(PageTextOf(prompt.UserMessage).Length, Is.LessThanOrEqualTo(4000));
            Assert.Fail("Pending: the prompt carries at most 4,000 characters of page text");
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
