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
}
