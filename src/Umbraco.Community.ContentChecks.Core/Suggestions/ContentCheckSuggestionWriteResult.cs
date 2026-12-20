namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// How a <see cref="IContentCheckSuggestionWriter"/> call ended: with a value, a refusal that
/// says what it needs, or a failure.
/// </summary>
internal sealed record ContentCheckSuggestionWriteResult
{
    private ContentCheckSuggestionWriteResult(ContentCheckSuggestionWriteStatus status)
    {
        Status = status;
    }

    /// <summary>
    /// Gets how the call ended.
    /// </summary>
    public ContentCheckSuggestionWriteStatus Status { get; }

    /// <summary>
    /// Gets a value indicating whether the writer declined to write a value.
    /// </summary>
    public bool Declined => Status == ContentCheckSuggestionWriteStatus.Declined;

    /// <summary>
    /// Gets the value written, in the field's stored form. Set only when <see cref="Status"/> is Written.
    /// </summary>
    public string? Value { get; private init; }

    /// <summary>
    /// Gets what the writer needs to know before it can write a value. Set only when declined.
    /// </summary>
    public string? Reason { get; private init; }

    /// <summary>
    /// Gets why the call failed. Set only when <see cref="Status"/> is Failed.
    /// </summary>
    public ContentCheckSuggestionFailureCategory? FailureCategory { get; private init; }

    /// <summary>
    /// Gets technical detail about a failure, for logging only. Never put it in a response.
    /// </summary>
    public string? Details { get; private init; }

    /// <summary>
    /// Creates a result that carries a written value.
    /// </summary>
    /// <param name="value">The value, in the field's stored form.</param>
    /// <returns>The result.</returns>
    public static ContentCheckSuggestionWriteResult Written(string value)
        => new(ContentCheckSuggestionWriteStatus.Written) { Value = value };

    /// <summary>
    /// Creates a result for a writer that declined to write a value.
    /// </summary>
    /// <param name="reason">What the writer needs to know.</param>
    /// <returns>The result.</returns>
    public static ContentCheckSuggestionWriteResult Decline(string reason)
        => new(ContentCheckSuggestionWriteStatus.Declined) { Reason = reason };

    /// <summary>
    /// Creates a result for a call that failed.
    /// </summary>
    /// <param name="category">Why it failed.</param>
    /// <param name="details">Technical detail, for logging only. Never put it in a response.</param>
    /// <returns>The result.</returns>
    public static ContentCheckSuggestionWriteResult Failed(ContentCheckSuggestionFailureCategory category, string? details)
        => new(ContentCheckSuggestionWriteStatus.Failed) { FailureCategory = category, Details = details };
}
