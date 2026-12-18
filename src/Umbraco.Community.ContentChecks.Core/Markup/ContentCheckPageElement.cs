using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// One image, link or heading found in the rendered page.
/// </summary>
internal sealed class ContentCheckPageElement
{
    private ContentCheckTargetElement? _targetElement;

    /// <summary>
    /// Gets the parsed node.
    /// </summary>
    public required HtmlNode Node { get; init; }

    /// <summary>
    /// Gets the element's zero-based position among all elements in document order.
    /// </summary>
    public required int Position { get; init; }

    /// <summary>
    /// Gets a CSS selector that finds the element in the rendered page.
    /// </summary>
    public required string Locator { get; init; }

    /// <summary>
    /// Gets a short piece of the element's markup.
    /// </summary>
    public required string Snippet { get; init; }

    /// <summary>
    /// Gets a short plain-text line that names the element for the editor; <c>null</c> when there is none.
    /// </summary>
    public string? Quote { get; init; }

    /// <summary>
    /// Gets a value indicating whether the element is inside the content area and not inside an
    /// excluded region (header, footer, nav or <c>[data-contentchecks-ignore]</c>).
    /// </summary>
    public required bool InContentArea { get; init; }

    /// <summary>
    /// Gets the locator and snippet as a result target element. Always the same instance for one
    /// element, so a target can be traced back to the element it was made from.
    /// </summary>
    /// <returns>The target element.</returns>
    public ContentCheckTargetElement ToTargetElement()
        => _targetElement ??= new ContentCheckTargetElement { Locator = Locator, Snippet = Snippet, Quote = Quote };
}
