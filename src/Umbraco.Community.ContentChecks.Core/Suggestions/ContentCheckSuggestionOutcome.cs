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
internal sealed record ContentCheckSuggestionOutcome(
    ContentCheckSuggestionStatus Status,
    string? Value,
    string? BasedOn,
    string? DisplayValue,
    IReadOnlyList<string> Fixed,
    IReadOnlyList<string> StillOpen,
    IReadOnlyList<string> NotReChecked,
    string? Reason,
    ContentCheckSuggestionFailureCategory? FailureCategory = null);
