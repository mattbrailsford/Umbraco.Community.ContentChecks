using Umbraco.Community.ContentChecks.AI.Suggestions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// Builds write requests for the prompt specs.
/// </summary>
internal static class SuggestionPrompts
{
    public static ContentCheckSuggestionWriteRequest Request(
        IReadOnlyList<KeyValuePair<string, string>>? otherFields = null,
        IReadOnlyList<string>? earlier = null,
        string editorAlias = "Umbraco.TextBox",
        string value = "Old value")
        => new(
            new ContentCheckLocatedField("metaDescription", value, null, null, editorAlias, Guid.NewGuid(), 160, "Meta description"),
            [
                new ContentCheckSuggestionProblem("Too long", RequirementLevel.Mandatory),
                new ContentCheckSuggestionProblem("No call to action", RequirementLevel.Recommended),
            ],
            new ContentCheckSuggestionPageContext("Home", "Meta description", otherFields ?? []),
            earlier ?? []);

    public static string PageTextOf(string userMessage)
    {
        var at = userMessage.IndexOf(SuggestionPromptBuilder.PageTextHeading, StringComparison.Ordinal);
        return at < 0 ? string.Empty : userMessage[(at + SuggestionPromptBuilder.PageTextHeading.Length + 1)..];
    }
}
