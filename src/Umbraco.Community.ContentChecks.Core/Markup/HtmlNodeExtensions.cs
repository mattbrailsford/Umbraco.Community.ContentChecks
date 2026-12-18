using HtmlAgilityPack;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Helpers for reading rendered markup.
/// </summary>
internal static class HtmlNodeExtensions
{
    /// <summary>
    /// Gets the children that show something: elements and text with more than whitespace, not comments.
    /// </summary>
    /// <param name="node">The parent node.</param>
    /// <returns>The visible children, in order.</returns>
    public static IEnumerable<HtmlNode> VisibleChildren(this HtmlNode node)
        => node.ChildNodes.Where(n => n.NodeType switch
        {
            HtmlNodeType.Comment => false,
            HtmlNodeType.Text => !string.IsNullOrWhiteSpace(HtmlEntity.DeEntitize(n.InnerText)),
            _ => true,
        });
}
