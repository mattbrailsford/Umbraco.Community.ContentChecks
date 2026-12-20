namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// The result of asking for a suggestion for one field.
/// </summary>
/// <param name="Status">How the request ended.</param>
/// <param name="Value">The field's new value, in its stored form. Set for <see cref="ContentCheckSuggestionStatus.Suggested"/>.</param>
/// <param name="BasedOn">The field's value the suggestion was written from, in its stored form.</param>
/// <param name="DisplayValue">The new value as plain text, or as HTML for Rich Text.</param>
/// <param name="Fixed">The instructions the new value fixes.</param>
/// <param name="StillOpen">The instructions the new value doesn't fix.</param>
/// <param name="NotReChecked">Problems found in the page's HTML, which are only checked after Save.</param>
/// <param name="Reason">What the writer needs to know. Set for <see cref="ContentCheckSuggestionStatus.Declined"/>.</param>
/// <param name="FailureCategory">Why the writer failed. Set only on the outcome of an attempt that ended
/// <see cref="ContentCheckSuggestionOperationStatus.WriterFailed"/>, which has no suggestion to report.</param>
/// <param name="FailureDetails">Technical detail about the failure, for logging only. Never put it in a response.</param>
/// <param name="ValueIsJson">Whether the value and what it is based on are JSON text because the field is Rich Text; any other field's are plain text, even when they look like JSON.</param>
internal sealed record ContentCheckSuggestionOutcome(
    ContentCheckSuggestionStatus Status,
    string? Value,
    string? BasedOn,
    string? DisplayValue,
    IReadOnlyList<string> Fixed,
    IReadOnlyList<string> StillOpen,
    IReadOnlyList<string> NotReChecked,
    string? Reason,
    ContentCheckSuggestionFailureCategory? FailureCategory = null,
    string? FailureDetails = null,
    bool ValueIsJson = false)
{
    /// <summary>
    /// Creates the outcome for one field, so <see cref="ValueIsJson"/> is decided in one place: by the
    /// field's editor, never by the shape of its value.
    /// </summary>
    /// <param name="editorAlias">The field's property editor alias.</param>
    /// <param name="status">How the request ended.</param>
    /// <param name="value">The new value, in its stored form.</param>
    /// <param name="basedOn">The value the suggestion was written from, in its stored form.</param>
    /// <param name="displayValue">The new value as plain text, or as HTML for Rich Text.</param>
    /// <param name="fixes">The instructions the new value fixes.</param>
    /// <param name="stillOpen">The instructions the new value doesn't fix.</param>
    /// <param name="notReChecked">Problems only checked after Save.</param>
    /// <param name="reason">What the writer needs to know, for a declined request.</param>
    /// <returns>The outcome.</returns>
    internal static ContentCheckSuggestionOutcome ForField(
        string? editorAlias,
        ContentCheckSuggestionStatus status,
        string? value,
        string? basedOn,
        string? displayValue,
        IReadOnlyList<string> fixes,
        IReadOnlyList<string> stillOpen,
        IReadOnlyList<string> notReChecked,
        string? reason)
        => new(status, value, basedOn, displayValue, fixes, stillOpen, notReChecked, reason, ValueIsJson: ContentCheckRichTextValue.IsRichText(editorAlias));

    /// <summary>
    /// Creates the outcome of an attempt whose writer failed. It has no suggestion to report.
    /// </summary>
    /// <param name="category">Why the writer failed.</param>
    /// <param name="details">Technical detail, for logging only.</param>
    /// <returns>The outcome.</returns>
    internal static ContentCheckSuggestionOutcome WriterFailed(ContentCheckSuggestionFailureCategory category, string? details)
        => new(ContentCheckSuggestionStatus.NoPassingValue, null, null, null, [], [], [], null, category, details);

    /// <summary>
    /// Creates the outcome of an attempt that had no writer to ask. It has no suggestion to report.
    /// </summary>
    /// <returns>The outcome.</returns>
    internal static ContentCheckSuggestionOutcome WriterUnavailable()
        => new(ContentCheckSuggestionStatus.NoPassingValue, null, null, null, [], [], [], null);
}
