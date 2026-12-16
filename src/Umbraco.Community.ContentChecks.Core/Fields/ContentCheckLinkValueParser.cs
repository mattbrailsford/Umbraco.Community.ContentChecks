using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Umbraco.Cms.Core;

namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// Turns the stored value of a Content Picker, Multinode Treepicker, Multi URL Picker, Media Picker
/// or Rich Text property into the links it holds. Any other editor, and any empty or malformed
/// value, gives no links; it never throws.
/// </summary>
internal static partial class ContentCheckLinkValueParser
{
    private static readonly IReadOnlyList<ContentCheckLinkReference> _none = [];

    /// <summary>
    /// Reads the links in one property value.
    /// </summary>
    /// <param name="propertyEditorAlias">The property's editor alias.</param>
    /// <param name="value">The raw value: a string, a JSON node or element, or a typed object.</param>
    /// <returns>The links, in the order they appear in the value.</returns>
    public static IReadOnlyList<ContentCheckLinkReference> Parse(string? propertyEditorAlias, object? value)
    {
        if (value is null)
        {
            return _none;
        }

        try
        {
            return propertyEditorAlias switch
            {
                Constants.PropertyEditors.Aliases.ContentPicker => ParseUdiList(value, includeMedia: false),
                Constants.PropertyEditors.Aliases.MultiNodeTreePicker => ParseUdiList(value, includeMedia: true),
                Constants.PropertyEditors.Aliases.MultiUrlPicker => ParseMultiUrl(value),
                Constants.PropertyEditors.Aliases.MediaPicker3 => ParseMediaPicker(value),
                Constants.PropertyEditors.Aliases.RichText => ParseRichText(value),
                _ => _none,
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException or RegexMatchTimeoutException)
        {
            // A value the editor can't have written (hand-edited or migrated data): no links.
            return _none;
        }
    }

    private static IReadOnlyList<ContentCheckLinkReference> ParseUdiList(object value, bool includeMedia)
    {
        var text = value as string;
        if (text is null && ToNode(value) is JsonValue jsonValue)
        {
            jsonValue.TryGetValue(out text);
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return _none;
        }

        var results = new List<ContentCheckLinkReference>();
        foreach (var part in text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (TryParseKey(part, out var key, out var isMedia, allowBareGuid: !includeMedia)
                && (includeMedia || !isMedia))
            {
                results.Add(isMedia ? ContentCheckLinkReference.ForMedia(key) : ContentCheckLinkReference.ForDocument(key));
            }
        }

        return results;
    }

    private static IReadOnlyList<ContentCheckLinkReference> ParseMultiUrl(object value)
    {
        var results = new List<ContentCheckLinkReference>();
        foreach (var item in Items(ToNode(value)))
        {
            var type = Text(item, "type");
            var url = Text(item, "url");
            var queryString = Text(item, "queryString");
            var key = Guid.TryParse(Text(item, "unique"), out var unique) ? unique : (Guid?)null;
            var isMedia = string.Equals(type, "media", StringComparison.OrdinalIgnoreCase);
            if (key is null && TryParseKey(Text(item, "udi"), out var udiKey, out var udiMedia, allowBareGuid: false))
            {
                key = udiKey;
                isMedia = udiMedia;
            }

            var isExternal = string.Equals(type, "external", StringComparison.OrdinalIgnoreCase);
            var isInternalType = string.Equals(type, "document", StringComparison.OrdinalIgnoreCase) || isMedia;
            if (key is not null && !isExternal)
            {
                results.Add(isMedia ? ContentCheckLinkReference.ForMedia(key.Value) : ContentCheckLinkReference.ForDocument(key.Value));
            }
            else if (!isInternalType && !string.IsNullOrWhiteSpace(url))
            {
                // The CMS renders Url + QueryString for every link type.
                results.Add(ContentCheckLinkReference.ForExternal(url + queryString));
            }
        }

        return results;
    }

    private static IReadOnlyList<ContentCheckLinkReference> ParseMediaPicker(object value)
    {
        var results = new List<ContentCheckLinkReference>();
        foreach (var item in Items(ToNode(value)))
        {
            if (Guid.TryParse(Text(item, "mediaKey"), out var key))
            {
                results.Add(ContentCheckLinkReference.ForMedia(key));
            }
        }

        return results;
    }

    private static IReadOnlyList<ContentCheckLinkReference> ParseRichText(object value)
    {
        var markup = ReadMarkup(value);
        if (string.IsNullOrWhiteSpace(markup))
        {
            return _none;
        }

        var results = new List<ContentCheckLinkReference>();
        foreach (Match tag in TagRegex().Matches(markup))
        {
            var isImage = tag.Groups[1].Value.Equals("img", StringComparison.OrdinalIgnoreCase);
            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match attribute in AttributeRegex().Matches(tag.Groups[2].Value))
            {
                var attributeValue = attribute.Groups[2].Success ? attribute.Groups[2].Value : attribute.Groups[3].Value;
                attributes.TryAdd(attribute.Groups[1].Value, WebUtility.HtmlDecode(attributeValue));
            }

            if (isImage)
            {
                if (attributes.TryGetValue("data-udi", out var udi)
                    && TryParseKey(udi, out var mediaKey, out var isMedia, allowBareGuid: false)
                    && isMedia)
                {
                    results.Add(ContentCheckLinkReference.ForMedia(mediaKey));
                }

                continue;
            }

            if (attributes.TryGetValue("href", out var href))
            {
                AddHref(results, href.Trim(), attributes.TryGetValue("type", out var type) ? type : null);
            }
        }

        return results;
    }

    private static void AddHref(List<ContentCheckLinkReference> results, string href, string? type)
    {
        var local = LocalLinkRegex().Match(href);
        if (local.Success)
        {
            if (TryParseKey(local.Groups[1].Value, out var key, out var isMedia, allowBareGuid: true))
            {
                var media = isMedia || (!local.Groups[1].Value.StartsWith("umb://", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(type, "media", StringComparison.OrdinalIgnoreCase));
                results.Add(media ? ContentCheckLinkReference.ForMedia(key) : ContentCheckLinkReference.ForDocument(key));
            }

            return;
        }

        if (href.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            || href.StartsWith('/'))
        {
            results.Add(ContentCheckLinkReference.ForExternal(href));
        }
    }

    /// <summary>
    /// Reads the markup out of a Rich Text value: a JSON object with a <c>markup</c> member, or the markup itself.
    /// </summary>
    /// <param name="value">The raw Rich Text value.</param>
    /// <returns>The markup, or <c>null</c> when the value holds none.</returns>
    internal static string? ReadMarkup(object value)
    {
        var node = ToNode(value);
        if (node is JsonObject obj)
        {
            return Text(obj, "markup");
        }

        if (node is JsonValue jsonValue && jsonValue.TryGetValue<string>(out var text))
        {
            var trimmed = text.TrimStart();
            if (trimmed.StartsWith('{'))
            {
                try
                {
                    return JsonNode.Parse(text) is JsonObject parsed ? Text(parsed, "markup") : null;
                }
                catch (JsonException)
                {
                    // Markup that merely starts with a brace: treat it as markup.
                }
            }

            return text;
        }

        return null;
    }

    // A string stays a string unless it is JSON; other objects go through System.Text.Json.
    private static JsonNode? ToNode(object value)
    {
        switch (value)
        {
            case JsonNode node:
                return node;
            case JsonElement element:
                return JsonSerializer.SerializeToNode(element);
            case string text:
                var trimmed = text.TrimStart();
                if (trimmed.StartsWith('[') || trimmed.StartsWith('{'))
                {
                    try
                    {
                        return JsonNode.Parse(text);
                    }
                    catch (JsonException)
                    {
                        return JsonValue.Create(text);
                    }
                }

                return JsonValue.Create(text);
            default:
                try
                {
                    return JsonSerializer.SerializeToNode(value);
                }
                catch (Exception)
                {
                    // An arbitrary typed object may not serialise (cycles, unsupported members): no links.
                    return null;
                }
        }
    }

    private static IEnumerable<JsonObject> Items(JsonNode? node)
        => node is JsonArray array ? array.OfType<JsonObject>() : [];

    // Reads a string property case-insensitively, so typed objects serialized with other casing work.
    private static string? Text(JsonObject obj, string name)
    {
        foreach (var (key, node) in obj)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)
                && node is JsonValue v
                && v.TryGetValue<string>(out var text))
            {
                return text;
            }
        }

        return null;
    }

    private static bool TryParseKey(string? text, out Guid key, out bool isMedia, bool allowBareGuid)
    {
        key = default;
        isMedia = false;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var match = UdiRegex().Match(text.Trim());
        if (match.Success)
        {
            isMedia = match.Groups[1].Value.Equals("media", StringComparison.OrdinalIgnoreCase);
            return Guid.TryParse(match.Groups[2].Value, out key);
        }

        return allowBareGuid && Guid.TryParse(text.Trim(), out key);
    }

    [GeneratedRegex(@"^umb://(document|media)/([0-9a-fA-F\-]{32,36})$", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex UdiRegex();

    [GeneratedRegex(@"^/?(?:\{|%7B)localLink:([^}%]+)(?:\}|%7D)", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LocalLinkRegex();

    [GeneratedRegex(@"<(a|img)\b([^>]*)>", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TagRegex();

    [GeneratedRegex(@"([\w:-]+)\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AttributeRegex();
}
