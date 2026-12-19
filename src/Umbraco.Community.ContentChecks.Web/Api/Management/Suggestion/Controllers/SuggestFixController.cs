using System.Text.Json;
using System.Text.Json.Nodes;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;
using Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Models;
using Umbraco.Community.ContentChecks.Web.Authorization;
using Umbraco.Community.ContentChecks.Web.Suggestions;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Controllers;

/// <summary>
/// Controller that returns a checked suggestion for one field. The caller needs Update on the page,
/// as saving does, and not Content Checks section access: it is an editor's tool.
/// </summary>
[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.Suggestion.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.Suggestion.RouteSegment)]
public class SuggestFixController : ContentChecksApiControllerBase
{
    private readonly IContentService _contentService;
    private readonly IAuthorizationService _authorizationService;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IServiceProvider _serviceProvider;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<SuggestFixController> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuggestFixController"/> class.
    /// </summary>
    /// <param name="contentService">Resolves the page by key.</param>
    /// <param name="authorizationService">Says whether the user may update the page.</param>
    /// <param name="backOfficeSecurityAccessor">Resolves the current user, for the rate limit.</param>
    /// <param name="serviceProvider">Resolves the suggestion service and rate limiter, which are internal to the package.</param>
    /// <param name="timeProvider">The clock the request's timeout runs on.</param>
    /// <param name="logger">Logs provider failures an administrator must act on.</param>
    public SuggestFixController(
        IContentService contentService,
        IAuthorizationService authorizationService,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IServiceProvider serviceProvider,
        TimeProvider timeProvider,
        ILogger<SuggestFixController> logger)
    {
        _contentService = contentService;
        _authorizationService = authorizationService;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _serviceProvider = serviceProvider;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    /// <summary>
    /// Suggest a new value for one field, proven to pass its checks.
    /// </summary>
    /// <param name="requestModel">The field, and the value it has in the editor now.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>How the request ended, and the value when one passes.</returns>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SuggestFixResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> Suggest(SuggestFixRequestModel requestModel, CancellationToken cancellationToken)
    {
        // Authorize first, then look the page up: the CMS's permission check lets an unknown key
        // through, so a missing page is a 404 and a real page without Update is a 403, never the
        // other way round. The 403 is in the OpenAPI document already, so it is not declared here.
        if (!await ContentChecksRunAccess.CanStartAsync(_authorizationService, User, [requestModel.ContentKey]))
        {
            return Forbid();
        }

        var page = _contentService.GetById(requestModel.ContentKey);
        if (page is null)
        {
            return NotFound(CreateProblemDetails("Content not found", "The specified content item could not be found."));
        }

        var rootValueText = RootValueText(requestModel.RootValue);
        if (TooLarge(rootValueText, requestModel.EarlierSuggestions) is { } tooLarge)
        {
            return BadRequest(CreateProblemDetails("Request too large", tooLarge));
        }

        var userKey = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key ?? Guid.Empty;
        if (!_serviceProvider.GetRequiredService<ContentCheckSuggestionRateLimiter>().TryAcquire(userKey.ToString(), out var retryAfterSeconds))
        {
            Response.Headers.RetryAfter = retryAfterSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture);

            // The backoffice's response handling drops headers it doesn't know, so the seconds also
            // ride in the body for the client to read.
            var tooMany = CreateProblemDetails("Too many requests", "Too many suggestions were asked for in a minute. Try again shortly.");
            tooMany.Extensions["retryAfterSeconds"] = retryAfterSeconds;
            return StatusCode(StatusCodes.Status429TooManyRequests, tooMany);
        }

        var path = requestModel.Path
            .Select(step => new ContentCheckLocationStep { PropertyAlias = step.PropertyAlias, ElementKey = step.ElementKey })
            .ToList();

        // The request's own cancellation, plus a cap on how long the AI provider may take.
        using var timeout = new CancellationTokenSource(Constants.ManagementApi.Feature.Suggestion.RequestTimeout, _timeProvider);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);

        Cms.Core.Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus> attempt;
        try
        {
            attempt = await _serviceProvider.GetRequiredService<IContentCheckSuggestionService>().SuggestAsync(
                page,
                requestModel.PropertyAlias,
                path,
                rootValueText,
                requestModel.Culture,
                requestModel.Segment,
                requestModel.EarlierSuggestions,
                linked.Token);
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            return ProviderFailed(ContentCheckSuggestionFailureCategory.Transient);
        }

        var outcome = attempt.Result!;
        return attempt.Status switch
        {
            ContentCheckSuggestionOperationStatus.Success => Ok(ToResponse(outcome)),
            ContentCheckSuggestionOperationStatus.FieldNotFound => NotFound(CreateProblemDetails(
                "Field not found",
                "The block or field could not be found on the page or in the value sent.")),
            ContentCheckSuggestionOperationStatus.FieldUnsupported => BadRequest(CreateProblemDetails(
                "Field not supported",
                "A suggestion can only be written for a Textbox, Textarea or Rich Text field.")),
            ContentCheckSuggestionOperationStatus.WriterUnavailable => Conflict(CreateProblemDetails(
                "Suggestions are not available",
                "No AI writer or chat profile is set up for suggestions.")),
            _ => ProviderFailed(outcome.FailureCategory ?? ContentCheckSuggestionFailureCategory.Unknown, outcome.FailureDetails),
        };
    }

    private static SuggestFixResponseModel ToResponse(ContentCheckSuggestionOutcome outcome) => new()
    {
        Status = outcome.Status switch
        {
            ContentCheckSuggestionStatus.Suggested => SuggestFixStatus.Suggested,
            ContentCheckSuggestionStatus.Declined => SuggestFixStatus.Declined,
            ContentCheckSuggestionStatus.NoPassingValue => SuggestFixStatus.NoPassingValue,
            ContentCheckSuggestionStatus.NothingToFix => SuggestFixStatus.NothingToFix,
            ContentCheckSuggestionStatus.NotReCheckable => SuggestFixStatus.NotReCheckable,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome.Status, "The outcome status has no API status."),
        },
        Value = ToJsonValue(outcome.Value),
        BasedOn = ToJsonValue(outcome.BasedOn),
        DisplayValue = outcome.DisplayValue,
        Fixed = outcome.Fixed,
        StillOpen = outcome.StillOpen,
        NotReChecked = outcome.NotReChecked,
        Reason = outcome.Reason,
    };

    // The reason the request is too big for a paid AI call, or null when it is within the limits.
    private static string? TooLarge(string? rootValueText, IReadOnlyList<string> earlierSuggestions)
    {
        var maxBytes = Constants.ManagementApi.Feature.Suggestion.MaxRootValueBytes;
        if (rootValueText is not null && System.Text.Encoding.UTF8.GetByteCount(rootValueText) > maxBytes)
        {
            return $"The value sent is larger than {maxBytes / 1024} KB.";
        }

        if (earlierSuggestions.Count > Constants.ManagementApi.Feature.Suggestion.MaxEarlierSuggestions)
        {
            return $"More than {Constants.ManagementApi.Feature.Suggestion.MaxEarlierSuggestions} earlier suggestions were sent.";
        }

        if (earlierSuggestions.Any(s => s?.Length > Constants.ManagementApi.Feature.Suggestion.MaxEarlierSuggestionLength))
        {
            return $"An earlier suggestion is longer than {Constants.ManagementApi.Feature.Suggestion.MaxEarlierSuggestionLength} characters.";
        }

        return null;
    }

    // The page value as the service takes it: a string as is, anything else as its JSON text.
    private static string? RootValueText(object? rootValue) => rootValue switch
    {
        null => null,
        JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
        JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
        JsonElement element => element.GetRawText(),
        _ => rootValue.ToString(),
    };

    // Rich text and block values are stored as JSON text; send them as JSON. Plain text that
    // happens to start with a bracket and isn't JSON stays a string.
    private static object? ToJsonValue(string? stored)
    {
        if (stored is null)
        {
            return null;
        }

        var trimmed = stored.TrimStart();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            try
            {
                return JsonNode.Parse(stored);
            }
            catch (JsonException)
            {
                // Not JSON after all: plain text.
            }
        }

        return stored;
    }

    private IActionResult ProviderFailed(ContentCheckSuggestionFailureCategory category, string? details = null)
    {
        // Authentication and Unknown need someone to look at the provider setup. The details stay in
        // the log: they can carry a raw provider message, which never goes in a response.
        if (category is ContentCheckSuggestionFailureCategory.Authentication or ContentCheckSuggestionFailureCategory.Unknown)
        {
            _logger.LogError("The suggestion writer failed ({Category}): {Details}", category, details ?? "no details");
        }

        var problem = CreateProblemDetails("The AI provider failed", "The AI provider could not write a suggestion.");
        problem.Extensions["category"] = category.ToString();
        return StatusCode(StatusCodes.Status502BadGateway, problem);
    }
}
