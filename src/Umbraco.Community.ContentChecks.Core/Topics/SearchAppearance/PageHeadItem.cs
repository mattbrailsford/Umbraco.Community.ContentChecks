using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// What the page's <c>&lt;head&gt;</c> says about how the page looks in search results. The topic
/// collects exactly one, and each criterion reads the part it judges.
/// </summary>
internal sealed class PageHeadItem
{
    private const int MaxSnippetLength = 160;

    /// <summary>
    /// Initializes a new instance of the <see cref="PageHeadItem"/> class.
    /// </summary>
    /// <param name="head">The page's <c>&lt;head&gt;</c>, or <c>null</c> when it has none.</param>
    /// <param name="pageUrl">The page's own URL, or <c>null</c> when not known.</param>
    /// <param name="siteNames">What the site is called.</param>
    public PageHeadItem(HtmlNode? head, string? pageUrl, IReadOnlyList<string> siteNames)
    {
        PageUrl = pageUrl;
        SiteNames = siteNames;

        var elements = head?.Descendants().Where(n => n.NodeType == HtmlNodeType.Element).ToList() ?? [];

        var title = elements.FirstOrDefault(n => Is(n, "title"));
        TitleElement = title is null ? null : TargetOf(title, "title");
        Title = title is null ? string.Empty : Decode(title.InnerText);

        var description = elements.FirstOrDefault(n => IsMeta(n, "name", "description"));
        DescriptionElement = description is null ? null : TargetOf(description, "meta[name=\"description\"]");
        Description = description is null ? string.Empty : Decode(description.GetAttributeValue("content", string.Empty));

        var robots = elements.Where(n => IsMeta(n, "name", "robots")).ToList();
        RobotsElements = robots.Select(n => TargetOf(n, "meta[name=\"robots\"]")).ToList();
        RobotsDirectives = robots
            .SelectMany(n => Decode(n.GetAttributeValue("content", string.Empty)).Split(','))
            .Select(d => d.Trim().ToLowerInvariant())
            .Where(d => d.Length > 0)
            .ToHashSet(StringComparer.Ordinal);

        var canonical = elements.FirstOrDefault(n => Is(n, "link") && n.GetAttributeValue("rel", string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Contains("canonical", StringComparer.OrdinalIgnoreCase));
        CanonicalElement = canonical is null ? null : TargetOf(canonical, "link[rel=\"canonical\"]");
        Canonical = canonical is null ? null : Decode(canonical.GetAttributeValue("href", string.Empty));
    }

    /// <summary>
    /// Gets the title text, decoded and trimmed; empty when there is none.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the <c>title</c> element, or <c>null</c> when the page has none.
    /// </summary>
    public ContentCheckTargetElement? TitleElement { get; }

    /// <summary>
    /// Gets the description text, decoded and trimmed; empty when there is none.
    /// </summary>
    public string Description { get; }

    /// <summary>
    /// Gets the description <c>meta</c> element, or <c>null</c> when the page has none.
    /// </summary>
    public ContentCheckTargetElement? DescriptionElement { get; }

    /// <summary>
    /// Gets every directive of the robots meta tags, lower case.
    /// </summary>
    public IReadOnlySet<string> RobotsDirectives { get; }

    /// <summary>
    /// Gets the robots meta elements.
    /// </summary>
    public IReadOnlyList<ContentCheckTargetElement> RobotsElements { get; }

    /// <summary>
    /// Gets the canonical link's <c>href</c>, or <c>null</c> when the page has no canonical link.
    /// </summary>
    public string? Canonical { get; }

    /// <summary>
    /// Gets the canonical <c>link</c> element, or <c>null</c> when the page has none.
    /// </summary>
    public ContentCheckTargetElement? CanonicalElement { get; }

    /// <summary>
    /// Gets the page's own URL, or <c>null</c> when not known.
    /// </summary>
    public string? PageUrl { get; }

    /// <summary>
    /// Gets what the site is called.
    /// </summary>
    public IReadOnlyList<string> SiteNames { get; }

    private static bool Is(HtmlNode node, string name) => node.Name.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static bool IsMeta(HtmlNode node, string attribute, string value)
        => Is(node, "meta") && string.Equals(node.GetAttributeValue(attribute, string.Empty).Trim(), value, StringComparison.OrdinalIgnoreCase);

    private static string Decode(string value) => (HtmlEntity.DeEntitize(value) ?? string.Empty).Trim();

    private static ContentCheckTargetElement TargetOf(HtmlNode node, string locator)
    {
        var html = node.OuterHtml;
        return new ContentCheckTargetElement
        {
            Locator = locator,
            Snippet = html.Length <= MaxSnippetLength ? html : html[..MaxSnippetLength] + "…",
        };
    }
}
