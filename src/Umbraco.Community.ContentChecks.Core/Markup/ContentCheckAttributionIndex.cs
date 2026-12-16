using HtmlAgilityPack;
using Umbraco.Cms.Core;
using Umbraco.Community.ContentChecks.Core.Fields;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// What the page's fields say it should show: every image URL, link URL and heading text found in
/// the fields (and the node name), normalised so a rendered element can be matched against them.
/// </summary>
internal sealed class ContentCheckAttributionIndex
{
    private static readonly string[] _headingTags = ["h1", "h2", "h3", "h4", "h5", "h6"];

    private ContentCheckAttributionIndex(IReadOnlyList<ContentCheckOccurrence> occurrences)
        => Occurrences = occurrences;

    /// <summary>
    /// Gets an index with no occurrences.
    /// </summary>
    public static ContentCheckAttributionIndex Empty { get; } = new([]);

    /// <summary>
    /// Gets the occurrences, in field order.
    /// </summary>
    public IReadOnlyList<ContentCheckOccurrence> Occurrences { get; }

    /// <summary>
    /// Builds the index from the page's field values.
    /// </summary>
    /// <param name="values">The field values, from <see cref="ContentCheckFieldReader"/>.</param>
    /// <param name="nodeName">The content item's name for the run's culture, or <c>null</c>.</param>
    /// <param name="mediaUrl">Resolves a media key to its URL, or <c>null</c>.</param>
    /// <param name="documentUrl">Resolves a content key to its URL for the run's culture, or <c>null</c>.</param>
    /// <returns>The index.</returns>
    public static ContentCheckAttributionIndex Build(
        IReadOnlyList<ContentCheckFieldValue> values,
        string? nodeName,
        Func<Guid, string?> mediaUrl,
        Func<Guid, string?> documentUrl)
    {
        var occurrences = new List<ContentCheckOccurrence>();

        foreach (var field in values)
        {
            AddLinksAndImages(occurrences, field, mediaUrl, documentUrl);
            AddHeadings(occurrences, field);
        }

        Add(occurrences, ContentCheckAttributionKind.Heading, NormalizeHeading(nodeName), null);
        return new ContentCheckAttributionIndex(occurrences);
    }

    /// <summary>
    /// Normalises an image <c>src</c>: entities decoded, trimmed, query string and fragment removed.
    /// </summary>
    /// <param name="src">The raw value.</param>
    /// <returns>The key, or an empty string.</returns>
    public static string NormalizeImage(string? src)
    {
        var url = NormalizeLink(src);
        var cut = url.IndexOfAny(['?', '#']);
        return cut >= 0 ? url[..cut] : url;
    }

    /// <summary>
    /// Normalises a link <c>href</c>: entities decoded and trimmed.
    /// </summary>
    /// <param name="href">The raw value.</param>
    /// <returns>The key, or an empty string.</returns>
    public static string NormalizeLink(string? href)
        => string.IsNullOrWhiteSpace(href) ? string.Empty : HtmlEntity.DeEntitize(href).Trim();

    /// <summary>
    /// Normalises heading text: whitespace and non-breaking spaces collapsed to single spaces, trimmed.
    /// The caller decodes entities first when the text came from markup.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The key, or an empty string.</returns>
    public static string NormalizeHeading(string? text)
        => string.IsNullOrEmpty(text)
            ? string.Empty
            : string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static void AddLinksAndImages(
        List<ContentCheckOccurrence> occurrences,
        ContentCheckFieldValue field,
        Func<Guid, string?> mediaUrl,
        Func<Guid, string?> documentUrl)
    {
        var isMediaPicker = field.PropertyEditorAlias == Constants.PropertyEditors.Aliases.MediaPicker3;
        var isRichText = field.PropertyEditorAlias == Constants.PropertyEditors.Aliases.RichText;

        foreach (var reference in ContentCheckLinkValueParser.Parse(field.PropertyEditorAlias, field.Value))
        {
            switch (reference.Kind)
            {
                case ContentCheckLinkKind.Media when reference.Key is { } mediaKey:
                    var media = mediaUrl(mediaKey);
                    if (isMediaPicker || isRichText)
                    {
                        Add(occurrences, ContentCheckAttributionKind.Image, NormalizeImage(media), field);
                    }

                    // The parser can't tell a Rich Text image from a link to a media file.
                    if (!isMediaPicker)
                    {
                        Add(occurrences, ContentCheckAttributionKind.Link, NormalizeLink(media), field);
                    }

                    break;
                case ContentCheckLinkKind.Document when reference.Key is { } documentKey:
                    Add(occurrences, ContentCheckAttributionKind.Link, NormalizeLink(documentUrl(documentKey)), field);
                    break;
                case ContentCheckLinkKind.External:
                    Add(occurrences, ContentCheckAttributionKind.Link, NormalizeLink(reference.Url), field);
                    break;
            }
        }
    }

    private static void AddHeadings(List<ContentCheckOccurrence> occurrences, ContentCheckFieldValue field)
    {
        if (field.Value is null)
        {
            return;
        }

        if (field.PropertyEditorAlias == Constants.PropertyEditors.Aliases.TextBox)
        {
            // Not decoded: the page escapes it, so the rendered text decodes back to this.
            Add(occurrences, ContentCheckAttributionKind.Heading, NormalizeHeading(field.Value as string), field);
        }
        else if (field.PropertyEditorAlias == Constants.PropertyEditors.Aliases.RichText
            && ContentCheckLinkValueParser.ReadMarkup(field.Value) is { Length: > 0 } markup)
        {
            var document = new HtmlDocument();
            document.LoadHtml(markup);
            foreach (var node in document.DocumentNode.Descendants().Where(n => _headingTags.Contains(n.Name, StringComparer.OrdinalIgnoreCase)))
            {
                Add(occurrences, ContentCheckAttributionKind.Heading, NormalizeHeading(HtmlEntity.DeEntitize(node.InnerText)), field);
            }
        }
    }

    private static void Add(List<ContentCheckOccurrence> occurrences, ContentCheckAttributionKind kind, string key, ContentCheckFieldValue? field)
    {
        if (key.Length > 0)
        {
            occurrences.Add(new ContentCheckOccurrence(kind, key, field));
        }
    }
}
