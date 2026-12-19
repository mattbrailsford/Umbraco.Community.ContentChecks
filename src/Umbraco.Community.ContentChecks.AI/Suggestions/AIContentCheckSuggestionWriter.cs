using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Guardrails;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.PropertyValueOperations.Transformers;
using Umbraco.AI.Core.Providers.Errors;
using Umbraco.AI.Extensions;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Extensions;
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

    // The first call, plus one retry when the reply can't be read.
    private const int MaxChatCalls = 2;

    private readonly IAIChatService _chatService;
    private readonly SuggestionProfileResolver _profileResolver;
    private readonly SuggestionPromptBuilder _promptBuilder;
    private readonly RichTextSimplifiedPropertyValueTransformer _richTextTransformer;
    private readonly IAIPropertyValueDispatcher _dispatcher;
    private readonly ILogger<AIContentCheckSuggestionWriter> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="AIContentCheckSuggestionWriter"/> class.
    /// </summary>
    /// <param name="chatService">Umbraco.AI's chat service.</param>
    /// <param name="profileResolver">Finds the chat profile to write with.</param>
    /// <param name="promptBuilder">Builds the messages sent to the model.</param>
    /// <param name="richTextTransformer">Wraps a Rich Text reply's markup into the stored value.</param>
    /// <param name="dispatcher">Umbraco.AI's property value dispatcher, which puts a value inside nested blocks.</param>
    /// <param name="logger">The logger.</param>
    public AIContentCheckSuggestionWriter(
        IAIChatService chatService,
        SuggestionProfileResolver profileResolver,
        SuggestionPromptBuilder promptBuilder,
        RichTextSimplifiedPropertyValueTransformer richTextTransformer,
        IAIPropertyValueDispatcher dispatcher,
        ILogger<AIContentCheckSuggestionWriter> logger)
    {
        _chatService = chatService;
        _profileResolver = profileResolver;
        _promptBuilder = promptBuilder;
        _richTextTransformer = richTextTransformer;
        _dispatcher = dispatcher;
        _logger = logger;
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

        // A reply that isn't the agreed shape is retried once: a model sometimes answers in plain
        // text and then gets it right. The retry is here, not in the caller, so it costs the
        // editor one slot of the rate limit, not two.
        SuggestionReply? reply = null;
        for (var attempt = 0; attempt < MaxChatCalls && reply is null; attempt++)
        {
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

            if (response.TryGetResult<SuggestionReply>(out var parsed) && parsed is not null)
            {
                reply = parsed;
            }
        }

        if (reply is null)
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
    public async Task<string?> PlaceAsync(
        IContent page,
        string? rootValue,
        IReadOnlyList<ContentCheckLocationStep> path,
        string fieldAlias,
        string value,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
    {
        // A field on the page itself has nothing to descend through.
        if (path.Count == 0)
        {
            return value;
        }

        var segments = new List<AIPropertyPathSegment>();
        foreach (var step in path)
        {
            segments.Add(AIPropertyPathSegment.ForProperty(step.PropertyAlias));
            segments.Add(AIPropertyPathSegment.ForBlock(step.ElementKey));
        }

        segments.Add(AIPropertyPathSegment.ForProperty(fieldAlias));

        var variant = new AIVariantId(culture, segment);
        var variations = page.ContentType.Variations;
        var request = new AIPropertyValueDispatchRequest(
            segments,
            AIPropertyOperation.SetValue,
            new JsonObject { ["value"] = StoredValueToNode(value) },
            rootValue is null ? null : ParseOrNull(rootValue),
            new AIDocumentMetadata(page.ContentType.Key, [variant], variations.VariesByCulture(), variations.VariesBySegment(), page.Name))
        {
            Variant = variant,
        };

        var result = await _dispatcher.DispatchAsync(request, cancellationToken);
        if (!result.Success)
        {
            // Null leaves the field unfound on re-check, so the service counts the value as failing.
            _logger.LogWarning(
                "Could not place a suggested value for '{Alias}': {Code} {Message}",
                fieldAlias,
                result.Error!.Code,
                result.Error.Message);
            return null;
        }

        return result.NewRootValue?.ToJsonString();
    }

    // A Rich Text stored value is JSON text with a "markup" property and goes in as that object;
    // anything else (plain text, which may itself look like JSON) goes in as a string.
    private static JsonNode? StoredValueToNode(string value)
        => ParseOrNull(value) is JsonObject obj && obj.ContainsKey("markup") ? obj : JsonValue.Create(value);

    private static JsonNode? ParseOrNull(string stored)
    {
        try
        {
            return JsonNode.Parse(stored);
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON (a plain text value, or a stored value that is not yet JSON): the caller
            // treats null as "nothing to build on", so no exception is needed.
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
