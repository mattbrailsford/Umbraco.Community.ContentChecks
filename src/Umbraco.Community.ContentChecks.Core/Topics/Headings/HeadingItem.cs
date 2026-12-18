using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// One heading of the rendered page, or a bold paragraph that looks like one, as the Headings criteria judge it.
/// </summary>
internal sealed class HeadingItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HeadingItem"/> class.
    /// </summary>
    /// <param name="element">The page element.</param>
    /// <param name="isFake">Whether the element is a bold paragraph rather than an <c>h1</c> to <c>h6</c>.</param>
    public HeadingItem(ContentCheckPageElement element, bool isFake)
    {
        Element = element;
        IsFake = isFake;
        Level = isFake ? 0 : element.Node.Name[1] - '0';

        // Non-breaking spaces count as whitespace, so a heading holding only "&nbsp;" is empty.
        Text = (HtmlEntity.DeEntitize(element.Node.InnerText) ?? string.Empty).Trim();

        // An image with alt text still gives the heading a name, so it isn't empty.
        HasImage = !isFake && element.Node.Descendants("img").Any(i => !string.IsNullOrWhiteSpace(i.GetAttributeValue("alt", string.Empty)));
    }

    /// <summary>
    /// Gets the page element, so a finding can point at it.
    /// </summary>
    public ContentCheckPageElement Element { get; }

    /// <summary>
    /// Gets a value indicating whether this is a bold paragraph, not a real heading.
    /// </summary>
    public bool IsFake { get; }

    /// <summary>
    /// Gets the heading level, 1 to 6; 0 for a bold paragraph.
    /// </summary>
    public int Level { get; }

    /// <summary>
    /// Gets the text with entities decoded and whitespace trimmed.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether the heading holds an image with alt text.
    /// </summary>
    public bool HasImage { get; }
}
