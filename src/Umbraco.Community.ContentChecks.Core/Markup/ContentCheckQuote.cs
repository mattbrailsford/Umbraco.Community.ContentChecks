using HtmlAgilityPack;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Builds the short plain-text line that tells an editor which heading, link or image a finding is
/// about, such as <c>“Our services”</c>. Plain text only: no markup ever reaches the editor.
/// </summary>
internal static class ContentCheckQuote
{
    private const int MaxLength = 80;
    private const int MaxLinkTextLength = 50;
    private const int MaxHrefLength = 40;

    /// <summary>
    /// Builds the quote for a page element.
    /// </summary>
    /// <param name="node">The element's node.</param>
    /// <returns>The quote, or <c>null</c> when there is nothing sensible to show.</returns>
    public static string? ForElement(HtmlNode node)
    {
        var name = node.Name.ToLowerInvariant();
        return name switch
        {
            "img" => ForImage(node),
            "a" => ForLink(node),
            "p" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => ForHeading(node),
            _ => null,
        };
    }

    /// <summary>
    /// Builds the quote for text that was found in a field: from the match to the end of the line, cut short.
    /// </summary>
    /// <param name="text">The whole text.</param>
    /// <param name="matchIndex">Where the match starts.</param>
    /// <returns>The quote, or <c>null</c> when the text there is blank.</returns>
    public static string? ForMatch(string text, int matchIndex)
    {
        var rest = ContentCheckAttributionIndex.NormalizeText(text[matchIndex..]);
        return rest.Length == 0 ? null : Quoted(Shorten(rest, MaxLength));
    }

    private static string? ForHeading(HtmlNode node)
    {
        var text = Clean(node.InnerText);
        if (text.Length == 0)
        {
            text = ImageAlt(node);
        }

        return text.Length == 0 ? null : Quoted(Shorten(text, MaxLength));
    }

    private static string? ForLink(HtmlNode node)
    {
        var text = Clean(node.InnerText);
        if (text.Length == 0)
        {
            text = ImageAlt(node);
        }

        var href = ContentCheckAttributionIndex.NormalizeLink(node.GetAttributeValue("href", string.Empty));
        return (text.Length, href.Length) switch
        {
            (0, 0) => null,
            (0, _) => $"→ {Shorten(href, MaxHrefLength)}",
            (_, 0) => Quoted(Shorten(text, MaxLinkTextLength)),
            _ => $"{Quoted(Shorten(text, MaxLinkTextLength))} → {Shorten(href, MaxHrefLength)}",
        };
    }

    // The file name tells which image it is; alt text only stands in when there is no usable src.
    private static string? ForImage(HtmlNode node)
    {
        var src = ContentCheckAttributionIndex.NormalizeImage(node.GetAttributeValue("src", string.Empty));
        var fileName = src.StartsWith("data:", StringComparison.OrdinalIgnoreCase) ? string.Empty : Path.GetFileName(src);
        if (fileName.Length > 0)
        {
            return Shorten(fileName, MaxLength);
        }

        var alt = Clean(node.GetAttributeValue("alt", string.Empty));
        return alt.Length == 0 ? null : Quoted(Shorten(alt, MaxLength));
    }

    private static string ImageAlt(HtmlNode node)
        => string.Join(' ', node.Descendants("img").Select(i => Clean(i.GetAttributeValue("alt", string.Empty))).Where(a => a.Length > 0));

    private static string Clean(string? value)
        => ContentCheckAttributionIndex.NormalizeText(HtmlEntity.DeEntitize(value ?? string.Empty));

    private static string Quoted(string value) => $"“{value}”";

    private static string Shorten(string value, int max)
        => value.Length <= max ? value : value[..(max - 1)].TrimEnd() + "…";
}
