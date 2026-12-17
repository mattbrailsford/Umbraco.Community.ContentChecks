using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// One <c>&lt;a&gt;</c> of the rendered page, as the Links criteria judge it.
/// </summary>
internal sealed class LinkItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LinkItem"/> class.
    /// </summary>
    /// <param name="element">The page element for the link.</param>
    /// <param name="hasImageReportedByImagesCheck">Whether an image in the link is one the run's Images check reports.</param>
    public LinkItem(ContentCheckPageElement element, bool hasImageReportedByImagesCheck)
    {
        Element = element;

        var node = element.Node;
        HasHref = node.Attributes.Contains("href");
        Href = ContentCheckAttributionIndex.NormalizeLink(node.GetAttributeValue("href", string.Empty));
        AriaLabel = Clean(node.GetAttributeValue("aria-label", string.Empty));
        Title = Clean(node.GetAttributeValue("title", string.Empty));
        VisibleText = Clean(node.InnerText);
        ImageAlt = string.Join(' ', node.Descendants("img").Select(i => Clean(i.GetAttributeValue("alt", string.Empty))).Where(a => a.Length > 0));
        HasImageReportedByImagesCheck = hasImageReportedByImagesCheck;
        IsNewWindow = node.GetAttributeValue("target", string.Empty).Trim().Equals("_blank", StringComparison.OrdinalIgnoreCase);

        // An aria-label replaces the visible text for assistive technology, so it is the link text.
        Text = AriaLabel.Length > 0 ? AriaLabel : VisibleText.Length > 0 ? VisibleText : ImageAlt;
    }

    /// <summary>
    /// Gets the page element, so a finding can point at it.
    /// </summary>
    public ContentCheckPageElement Element { get; }

    /// <summary>
    /// Gets a value indicating whether the anchor has an <c>href</c> attribute, even an empty one.
    /// </summary>
    public bool HasHref { get; }

    /// <summary>
    /// Gets the <c>href</c> with entities decoded and surrounding whitespace removed; empty when there is none.
    /// </summary>
    public string Href { get; }

    /// <summary>
    /// Gets the <c>aria-label</c>, cleaned; empty when there is none.
    /// </summary>
    public string AriaLabel { get; }

    /// <summary>
    /// Gets the <c>title</c>, cleaned; empty when there is none.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the text shown inside the link, cleaned; empty when there is none.
    /// </summary>
    public string VisibleText { get; }

    /// <summary>
    /// Gets the alt text of the images inside the link, joined; empty when there is none.
    /// </summary>
    public string ImageAlt { get; }

    /// <summary>
    /// Gets a value indicating whether an image in the link is one the run's Images check reports
    /// (<c>alt-present</c> or <c>linked-image-alt</c>, when on), so the link need not be reported twice.
    /// </summary>
    public bool HasImageReportedByImagesCheck { get; }

    /// <summary>
    /// Gets the link text: the <c>aria-label</c> if there is one, else the visible text, else the alt text of its images.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether the link opens in a new window (<c>target="_blank"</c>).
    /// </summary>
    public bool IsNewWindow { get; }

    private static string Clean(string? value)
        => ContentCheckAttributionIndex.NormalizeText(HtmlEntity.DeEntitize(value ?? string.Empty));
}
