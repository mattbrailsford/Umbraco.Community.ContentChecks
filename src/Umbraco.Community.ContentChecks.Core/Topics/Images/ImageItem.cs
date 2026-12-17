using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// One <c>&lt;img&gt;</c> of the rendered page, as the Images criteria judge it.
/// </summary>
internal sealed class ImageItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImageItem"/> class.
    /// </summary>
    /// <param name="element">The page element for the image.</param>
    public ImageItem(ContentCheckPageElement element)
    {
        Element = element;

        var node = element.Node;
        var alt = node.Attributes["alt"];
        HasAlt = alt is not null;
        Alt = alt is null ? string.Empty : (HtmlEntity.DeEntitize(alt.Value) ?? string.Empty).Trim();

        Src = ContentCheckAttributionIndex.NormalizeImage(node.GetAttributeValue("src", string.Empty));
        FileName = Path.GetFileName(Src);

        var role = node.GetAttributeValue("role", string.Empty).Trim();
        IsPresentational = role.Equals("presentation", StringComparison.OrdinalIgnoreCase)
            || role.Equals("none", StringComparison.OrdinalIgnoreCase);

        IsOnlyChildOfLink = IsOnlyChildOfLinkNode(node);
    }

    /// <summary>
    /// Gets the page element, so a finding can point at it.
    /// </summary>
    public ContentCheckPageElement Element { get; }

    /// <summary>
    /// Gets a value indicating whether the image has an <c>alt</c> attribute, even an empty one.
    /// </summary>
    public bool HasAlt { get; }

    /// <summary>
    /// Gets the alt text with entities decoded and surrounding whitespace removed; empty when there is none.
    /// </summary>
    public string Alt { get; }

    /// <summary>
    /// Gets the <c>src</c> with entities decoded and the query string removed.
    /// </summary>
    public string Src { get; }

    /// <summary>
    /// Gets the last segment of <see cref="Src"/>, such as <c>hero-banner.jpg</c>.
    /// </summary>
    public string FileName { get; }

    /// <summary>
    /// Gets a value indicating whether <c>role</c> is <c>presentation</c> or <c>none</c>.
    /// </summary>
    public bool IsPresentational { get; }

    /// <summary>
    /// Gets a value indicating whether the image is the only content of a link.
    /// </summary>
    public bool IsOnlyChildOfLink { get; }

    // A <picture> or <span> around the image still leaves it the link's only content; a <picture>'s
    // <source> children are alternatives for the same image, not other content.
    private static bool IsOnlyChildOfLinkNode(HtmlNode node)
    {
        var current = node;
        while (current.ParentNode is { NodeType: HtmlNodeType.Element } parent)
        {
            if (parent.Name.Equals("a", StringComparison.OrdinalIgnoreCase))
            {
                return parent.Attributes.Contains("href") && OnlyContent(parent, current);
            }

            if (!parent.Name.Equals("picture", StringComparison.OrdinalIgnoreCase)
                && !parent.Name.Equals("span", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (!OnlyContent(parent, current))
            {
                return false;
            }

            current = parent;
        }

        return false;
    }

    private static bool OnlyContent(HtmlNode parent, HtmlNode child)
        => parent.VisibleChildren()
            .Where(n => !(parent.Name.Equals("picture", StringComparison.OrdinalIgnoreCase)
                && n.Name.Equals("source", StringComparison.OrdinalIgnoreCase)))
            .SequenceEqual([child]);
}
