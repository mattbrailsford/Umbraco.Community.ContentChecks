namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Why a suggestion writer failed, in terms the caller can act on.
/// </summary>
internal enum ContentCheckSuggestionFailureCategory
{
    /// <summary>A temporary fault, such as a timeout. Trying again may work.</summary>
    Transient,

    /// <summary>The AI provider is limiting requests. Trying again later may work.</summary>
    RateLimited,

    /// <summary>The AI provider rejected the credentials.</summary>
    Authentication,

    /// <summary>The AI provider refused the request, for example on a content policy.</summary>
    Blocked,

    /// <summary>Any other failure.</summary>
    Unknown,
}
