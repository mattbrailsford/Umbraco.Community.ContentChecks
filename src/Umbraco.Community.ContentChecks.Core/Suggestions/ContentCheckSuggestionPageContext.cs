namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// What the writer may know about the page around the field.
/// </summary>
/// <param name="PageName">The page's name.</param>
/// <param name="FieldName">The field's display name.</param>
/// <param name="OtherFields">The page's other text fields, as name and value pairs.</param>
internal sealed record ContentCheckSuggestionPageContext(
    string PageName,
    string FieldName,
    IReadOnlyList<KeyValuePair<string, string>> OtherFields);
