namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Everything a <see cref="IContentCheckSuggestionWriter"/> needs to write one new value.
/// </summary>
/// <param name="Field">The field to write a value for, with its value now and its character limit.</param>
/// <param name="Problems">The open problems to fix, in the order they matter.</param>
/// <param name="Page">The page around the field.</param>
/// <param name="EarlierSuggestions">Values already suggested and not wanted, to avoid repeating.</param>
internal sealed record ContentCheckSuggestionWriteRequest(
    ContentCheckLocatedField Field,
    IReadOnlyList<ContentCheckSuggestionProblem> Problems,
    ContentCheckSuggestionPageContext Page,
    IReadOnlyList<string> EarlierSuggestions);
