namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// Settings for writing suggestions, bound from <c>ContentChecks:Suggestions</c>.
/// </summary>
internal sealed class ContentChecksSuggestionOptions
{
    /// <summary>
    /// The configuration section these options are bound from.
    /// </summary>
    public const string SectionName = "ContentChecks:Suggestions";

    /// <summary>
    /// The alias of the Umbraco.AI chat profile that writes suggestions. Empty uses Umbraco.AI's
    /// default chat profile.
    /// </summary>
    public string? Profile { get; set; }
}
