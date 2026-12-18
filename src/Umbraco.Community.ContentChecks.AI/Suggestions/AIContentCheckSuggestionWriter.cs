using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.PropertyValueOperations.Transformers;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Constants = Umbraco.Cms.Core.Constants;

namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// Writes a new field value with Umbraco.AI: one structured chat call, then, for Rich Text, the
/// reply's markup is wrapped back into the field's stored form.
/// </summary>
internal sealed class AIContentCheckSuggestionWriter : IContentCheckSuggestionWriter
{
    /// <summary>
    /// The alias the chat call is made under, so it can be told apart in Umbraco.AI's audit log and settings.
    /// </summary>
    public const string ChatAlias = "content-check-suggest-fix";

    private readonly IAIChatService _chatService;
    private readonly SuggestionProfileResolver _profileResolver;
    private readonly SuggestionPromptBuilder _promptBuilder;
    private readonly RichTextSimplifiedPropertyValueTransformer _richTextTransformer;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIContentCheckSuggestionWriter"/> class.
    /// </summary>
    /// <param name="chatService">Umbraco.AI's chat service.</param>
    /// <param name="profileResolver">Finds the chat profile to write with.</param>
    /// <param name="promptBuilder">Builds the messages sent to the model.</param>
    /// <param name="richTextTransformer">Wraps a Rich Text reply's markup into the stored value.</param>
    public AIContentCheckSuggestionWriter(
        IAIChatService chatService,
        SuggestionProfileResolver profileResolver,
        SuggestionPromptBuilder promptBuilder,
        RichTextSimplifiedPropertyValueTransformer richTextTransformer)
    {
        _chatService = chatService;
        _profileResolver = profileResolver;
        _promptBuilder = promptBuilder;
        _richTextTransformer = richTextTransformer;
    }

    /// <inheritdoc />
    public async Task<bool> IsAvailableAsync(CancellationToken cancellationToken)
        => (await _profileResolver.ResolveProfileAliasAsync(cancellationToken)).Success;

    /// <inheritdoc />
    public async Task<ContentCheckSuggestionWriteResult> WriteAsync(
        ContentCheckSuggestionWriteRequest request, CancellationToken cancellationToken)
    {
        var profile = await _profileResolver.ResolveProfileAliasAsync(cancellationToken);
        if (!profile.Success)
        {
            return ContentCheckSuggestionWriteResult.Failed(
                ContentCheckSuggestionFailureCategory.Unknown, "No chat profile is available.");
        }

        var prompt = _promptBuilder.Build(request);
        ChatResponse response;
        try
        {
            // The profile's own system prompt is added ahead of ours by Umbraco.AI's profile middleware.
            response = await _chatService.GetChatResponseAsync(
                chat =>
                {
                    chat.WithAlias(ChatAlias).WithOutputSchema(AIOutputSchema.FromType<SuggestionReply>());
                    if (profile.Result is not null)
                    {
                        chat.WithProfile(profile.Result);
                    }
                },
                [new ChatMessage(ChatRole.System, prompt.SystemMessage), new ChatMessage(ChatRole.User, prompt.UserMessage)],
                cancellationToken);
        }
        catch (AIProviderException ex)
        {
            return ContentCheckSuggestionWriteResult.Failed(CategoryOf(ex.Category), ex.ToString());
        }
        catch (AIGuardrailBlockedException ex)
        {
            return ContentCheckSuggestionWriteResult.Failed(ContentCheckSuggestionFailureCategory.Blocked, ex.ToString());
        }

        if (response.FinishReason == ChatFinishReason.ContentFilter)
        {
            return ContentCheckSuggestionWriteResult.Failed(
                ContentCheckSuggestionFailureCategory.Unknown, "The reply was stopped by the provider's content filter.");
        }

        if (!response.TryGetResult<SuggestionReply>(out var reply) || reply is null)
        {
            return ContentCheckSuggestionWriteResult.Failed(
                ContentCheckSuggestionFailureCategory.Unknown, "The reply could not be read as a suggestion.");
        }

        if (reply.Declined)
        {
            return ContentCheckSuggestionWriteResult.Decline(reply.Reason ?? string.Empty);
        }

        if (string.IsNullOrWhiteSpace(reply.Value))
        {
            return ContentCheckSuggestionWriteResult.Failed(
                ContentCheckSuggestionFailureCategory.Unknown, "The reply held no value and did not decline.");
        }

        var isRichText = string.Equals(
            request.Field.EditorAlias, Constants.PropertyEditors.Aliases.RichText, StringComparison.OrdinalIgnoreCase);
        if (!isRichText)
        {
            return ContentCheckSuggestionWriteResult.Written(reply.Value);
        }

        // The field's existing blocks are kept: the transformer reads them from the current stored value.
        var current = (request.Field.Value is { } stored ? ParseOrNull(stored) : null) ?? new JsonObject();
        var wrapped = await _richTextTransformer.TransformToWriteValueAsync(
            JsonValue.Create(reply.Value), current, request.Field.DataTypeKey, cancellationToken);
        return wrapped is null
            ? ContentCheckSuggestionWriteResult.Failed(
                ContentCheckSuggestionFailureCategory.Unknown, "The Rich Text reply could not be turned into a value.")
            : ContentCheckSuggestionWriteResult.Written(wrapped.ToJsonString());
    }

    /// <inheritdoc />
    public Task<string?> PlaceAsync(
        IContent page,
        string? rootValue,
        IReadOnlyList<ContentCheckLocationStep> path,
        string fieldAlias,
        string value,
        CancellationToken cancellationToken)
        => throw new NotImplementedException("T11");

    private static JsonNode? ParseOrNull(string stored)
    {
        try
        {
            return JsonNode.Parse(stored);
        }
        catch (System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static ContentCheckSuggestionFailureCategory CategoryOf(AIProviderErrorCategory category)
        => category switch
        {
            AIProviderErrorCategory.Transient or AIProviderErrorCategory.NetworkError or AIProviderErrorCategory.Cancelled
                => ContentCheckSuggestionFailureCategory.Transient,
            AIProviderErrorCategory.RateLimited => ContentCheckSuggestionFailureCategory.RateLimited,
            AIProviderErrorCategory.Authentication => ContentCheckSuggestionFailureCategory.Authentication,
            AIProviderErrorCategory.InvalidRequest => ContentCheckSuggestionFailureCategory.Blocked,
            _ => ContentCheckSuggestionFailureCategory.Unknown,
        };
}
