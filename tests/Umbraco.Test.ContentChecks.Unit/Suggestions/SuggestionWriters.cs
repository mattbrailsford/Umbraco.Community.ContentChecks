using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.InlineChat;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.PropertyValueOperations.Transformers;
using Umbraco.Community.ContentChecks.AI.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// Builds an <see cref="AIContentCheckSuggestionWriter"/> over a faked <see cref="IAIChatService"/>
/// that answers with a given reply (or throws) and remembers the builder it was called with.
/// </summary>
internal sealed class SuggestionWriters
{
    private readonly Mock<IAIChatService> _chat = new();

    private SuggestionWriters(string? profileAlias, bool hasDefaultProfile, IAIPropertyValueDispatcher? dispatcher = null)
    {
        var profiles = profileAlias is null
            ? SuggestionProfiles.With()
            : SuggestionProfiles.With(SuggestionProfiles.Profile(profileAlias, AICapability.Chat));
        profiles.Setup(p => p.HasDefaultProfileAsync(AICapability.Chat, It.IsAny<CancellationToken>()))
            .ReturnsAsync(hasDefaultProfile);
        var resolver = SuggestionProfiles.Resolver(profiles, profileAlias, new Mock<ILogger<SuggestionProfileResolver>>());
        Writer = new AIContentCheckSuggestionWriter(
            _chat.Object,
            resolver,
            new SuggestionPromptBuilder(),
            new RichTextSimplifiedPropertyValueTransformer(),
            dispatcher ?? new Mock<IAIPropertyValueDispatcher>().Object,
            NullLogger<AIContentCheckSuggestionWriter>.Instance);
    }

    public AIContentCheckSuggestionWriter Writer { get; }

    /// <summary>Gets the alias the chat call was configured with.</summary>
    public string? AliasOfCall => Read<string?>("Alias");

    /// <summary>Gets the profile alias the chat call was configured with.</summary>
    public string? ProfileAliasOfCall => Read<string?>("ProfileAlias");

    /// <summary>Gets the profile id the chat call was configured with.</summary>
    public Guid? ProfileIdOfCall => Read<Guid?>("ProfileId");

    /// <summary>Gets the output schema the chat call was configured with.</summary>
    public object? OutputSchemaOfCall => Read<object?>("OutputSchema");

    private AIChatBuilder? Builder { get; set; }

    /// <summary>Creates a set-up with the default chat profile (no profile setting).</summary>
    public static SuggestionWriters WithDefaultProfile() => new(null, true);

    /// <summary>Creates a set-up with the default chat profile that places values with this dispatcher.</summary>
    public static SuggestionWriters WithDispatcher(IAIPropertyValueDispatcher dispatcher) => new(null, true, dispatcher);

    /// <summary>Creates a set-up with a named chat profile.</summary>
    public static SuggestionWriters WithProfile(string alias) => new(alias, false);

    /// <summary>Creates a set-up with no profile setting and no default chat profile.</summary>
    public static SuggestionWriters WithoutAnyProfile() => new(null, false);

    /// <summary>Makes the chat call answer with this reply text.</summary>
    public SuggestionWriters Replying(string text, ChatFinishReason? finishReason = null)
        => Setup(() => Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)) { FinishReason = finishReason }));

    /// <summary>Makes the chat calls answer with these reply texts in turn, the last one for any call after.</summary>
    public SuggestionWriters ReplyingInTurn(params string[] texts)
    {
        var remaining = new Queue<string>(texts);
        var last = texts[^1];
        return Setup(() => Task.FromResult(
            new ChatResponse(new ChatMessage(ChatRole.Assistant, remaining.Count > 0 ? remaining.Dequeue() : last))));
    }

    /// <summary>Gets how many times the chat service was called.</summary>
    public int ChatCalls { get; private set; }

    /// <summary>Makes the chat call throw.</summary>
    public SuggestionWriters Throwing(Exception exception)
        => Setup(() => throw exception);

    // The builder's read side is internal to Umbraco.AI, so the spec reads it by name.
    private T Read<T>(string property)
        => (T)typeof(AIChatBuilder)
            .GetProperty(property, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(Builder)!;

    private SuggestionWriters Setup(Func<Task<ChatResponse>> respond)
    {
        _chat.Setup(c => c.GetChatResponseAsync(
                It.IsAny<Action<AIChatBuilder>>(), It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<CancellationToken>()))
            .Returns((Action<AIChatBuilder> configure, IEnumerable<ChatMessage> _, CancellationToken _) =>
            {
                ChatCalls++;
                Builder = new AIChatBuilder();
                configure(Builder);
                return respond();
            });
        return this;
    }
}
