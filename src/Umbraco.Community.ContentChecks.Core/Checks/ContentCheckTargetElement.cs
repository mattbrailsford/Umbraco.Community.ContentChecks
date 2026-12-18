namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// The markup element a target points at.
/// </summary>
public sealed class ContentCheckTargetElement
{
    /// <summary>
    /// A selector that finds the element in the rendered page.
    /// </summary>
    public required string Locator { get; init; }

    /// <summary>
    /// A short piece of the element's markup, for showing the editor which one it is.
    /// </summary>
    public required string Snippet { get; init; }

    /// <summary>
    /// A short plain-text line that names the element for the editor, such as a heading's text.
    /// <c>null</c> when there is nothing sensible to show.
    /// </summary>
    public string? Quote { get; init; }
}
