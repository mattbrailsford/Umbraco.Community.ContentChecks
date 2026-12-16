using System.Text;
using HtmlAgilityPack;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// The rendered page as markup topics need it: where the content area is, and every image, link
/// and heading with its position, locator and snippet. Built in one pass over the parsed document.
/// </summary>
internal sealed class ContentCheckPageModel
{
    private const int MaxSnippetLength = 160;

    private static readonly HashSet<string> _excludedTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "header",
        "footer",
        "nav",
    };

    private static readonly HashSet<string> _headingTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "h1",
        "h2",
        "h3",
        "h4",
        "h5",
        "h6",
    };

    private ContentCheckPageModel()
    {
    }

    /// <summary>
    /// Gets the content area: the first <c>&lt;main&gt;</c>, else the first <c>[role="main"]</c>,
    /// else <c>null</c> (never the whole page).
    /// </summary>
    public HtmlNode? ContentArea { get; private init; }

    /// <summary>
    /// Gets every <c>img</c> in document order.
    /// </summary>
    public IReadOnlyList<ContentCheckPageElement> Images { get; private init; } = [];

    /// <summary>
    /// Gets every <c>a</c> with an <c>href</c> in document order.
    /// </summary>
    public IReadOnlyList<ContentCheckPageElement> Links { get; private init; } = [];

    /// <summary>
    /// Gets every <c>a</c> without an <c>href</c> in document order. Kept apart from <see cref="Links"/>
    /// so what reads links is unchanged; only the Links check judges these.
    /// </summary>
    public IReadOnlyList<ContentCheckPageElement> AnchorsWithoutHref { get; private init; } = [];

    /// <summary>
    /// Gets every <c>h1</c> to <c>h6</c> in document order.
    /// </summary>
    public IReadOnlyList<ContentCheckPageElement> Headings { get; private init; } = [];

    /// <summary>
    /// Gets every <c>p</c> whose only content is one <c>strong</c> or <c>b</c> element, in document
    /// order: a bold line standing in for a heading.
    /// </summary>
    public IReadOnlyList<ContentCheckPageElement> BoldParagraphs { get; private init; } = [];

    /// <summary>
    /// Builds the model from a parsed document.
    /// </summary>
    /// <param name="document">The parsed page.</param>
    /// <returns>The page model.</returns>
    public static ContentCheckPageModel Build(HtmlDocument document)
    {
        var root = document.DocumentNode;
        var area = FindContentArea(root);

        var images = new List<ContentCheckPageElement>();
        var links = new List<ContentCheckPageElement>();
        var anchorsWithoutHref = new List<ContentCheckPageElement>();
        var headings = new List<ContentCheckPageElement>();
        var boldParagraphs = new List<ContentCheckPageElement>();

        var position = 0;
        var stack = new Stack<(HtmlNode Node, bool InArea, bool Excluded)>();
        stack.Push((root, false, false));

        while (stack.Count > 0)
        {
            var (node, inArea, excluded) = stack.Pop();

            if (node.NodeType == HtmlNodeType.Element)
            {
                // R8 literally: an excluded ancestor anywhere above (even above <main>) excludes.
                if (node == area)
                {
                    inArea = true;
                }

                excluded |= IsExcluded(node);

                var list = node.Name.ToLowerInvariant() switch
                {
                    "img" => images,
                    "a" when node.Attributes.Contains("href") => links,
                    "a" => anchorsWithoutHref,
                    var name when _headingTags.Contains(name) => headings,
                    "p" when IsBoldOnly(node) => boldParagraphs,
                    _ => null,
                };

                list?.Add(new ContentCheckPageElement
                {
                    Node = node,
                    Position = position,
                    Locator = BuildLocator(node),
                    Snippet = BuildSnippet(node),
                    InContentArea = inArea && !excluded,
                });

                position++;
            }

            for (var i = node.ChildNodes.Count - 1; i >= 0; i--)
            {
                stack.Push((node.ChildNodes[i], inArea, excluded));
            }
        }

        return new ContentCheckPageModel
        {
            ContentArea = area,
            Images = images,
            Links = links,
            AnchorsWithoutHref = anchorsWithoutHref,
            Headings = headings,
            BoldParagraphs = boldParagraphs,
        };
    }

    private static bool IsBoldOnly(HtmlNode paragraph)
    {
        var content = paragraph.ChildNodes
            .Where(n => n.NodeType switch
            {
                HtmlNodeType.Comment => false,
                HtmlNodeType.Text => !string.IsNullOrWhiteSpace(HtmlEntity.DeEntitize(n.InnerText)),
                _ => true,
            })
            .ToList();

        return content.Count == 1
            && content[0].NodeType == HtmlNodeType.Element
            && (content[0].Name.Equals("strong", StringComparison.OrdinalIgnoreCase)
                || content[0].Name.Equals("b", StringComparison.OrdinalIgnoreCase));
    }

    private static HtmlNode? FindContentArea(HtmlNode root)
        => root.Descendants("main").FirstOrDefault()
            ?? root.Descendants().FirstOrDefault(n =>
                n.NodeType == HtmlNodeType.Element &&
                string.Equals(n.GetAttributeValue("role", string.Empty), "main", StringComparison.OrdinalIgnoreCase));

    private static bool IsExcluded(HtmlNode node)
        => _excludedTags.Contains(node.Name) || node.Attributes.Contains("data-contentchecks-ignore");

    private static string BuildLocator(HtmlNode node)
    {
        var name = node.Name.ToLowerInvariant();

        if (name == "img" && node.GetAttributeValue("src", null!) is { Length: > 0 } src)
        {
            return $"img[src=\"{Escape(src)}\"]";
        }

        if (name == "a" && node.GetAttributeValue("href", null!) is { Length: > 0 } href)
        {
            return $"a[href=\"{Escape(href)}\"]";
        }

        if (node.GetAttributeValue("id", null!) is { Length: > 0 } id && !id.Any(char.IsWhiteSpace))
        {
            return $"{name}[id=\"{Escape(id)}\"]";
        }

        // No stable attribute: path of tag:nth-of-type steps up to the root element.
        var steps = new List<string>();
        for (var current = node; current is { NodeType: HtmlNodeType.Element }; current = current.ParentNode)
        {
            var index = 1;
            for (var sibling = current.PreviousSibling; sibling is not null; sibling = sibling.PreviousSibling)
            {
                if (sibling.NodeType == HtmlNodeType.Element && sibling.Name == current.Name)
                {
                    index++;
                }
            }

            steps.Add($"{current.Name.ToLowerInvariant()}:nth-of-type({index})");
        }

        steps.Reverse();
        return string.Join(" > ", steps);
    }

    // Attribute values are decoded first so the selector matches the rendered page, then
    // escaped for a double-quoted CSS string.
    private static string Escape(string value)
        => HtmlEntity.DeEntitize(value)
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\a ")
            .Replace("\r", "\\d ");

    private static string BuildSnippet(HtmlNode node)
    {
        var html = node.OuterHtml;
        if (html.Length <= MaxSnippetLength)
        {
            return html;
        }

        return new StringBuilder(html, 0, MaxSnippetLength, MaxSnippetLength + 1).Append('…').ToString();
    }
}
