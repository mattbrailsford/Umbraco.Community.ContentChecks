namespace Umbraco.Community.ContentChecks.Core.PhraseLists;

/// <summary>
/// The phrase lists criteria match against (generic link text, alt text placeholders and so on),
/// per culture: built-in lists plus the site's own additions and removals.
/// </summary>
internal interface IContentCheckPhraseLists
{
    /// <summary>
    /// Gets the phrases of a list for a culture.
    /// </summary>
    /// <param name="listName">The list name, for example <c>genericLinkText</c>.</param>
    /// <param name="culture">The culture being checked, or <c>null</c> for an invariant check (English).</param>
    /// <returns>
    /// The phrases of the first culture in the lookup order that has any, trimmed. The set compares ignoring case,
    /// so <c>Contains</c> matches any casing. Empty (still a set) when no culture has the list.
    /// </returns>
    IReadOnlySet<string> Get(string listName, string? culture);
}
