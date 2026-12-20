using System.Net;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Umbraco.Cms.Core;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Reads a Rich Text field's stored value: its markup, and the keys of the blocks embedded in it.
/// </summary>
internal static partial class ContentCheckRichTextValue
{
    /// <summary>
    /// Whether a property editor is Rich Text. The one place a field's kind is decided: by its editor
    /// alias, never by the shape of its value.
    /// </summary>
    /// <param name="editorAlias">The property editor's alias.</param>
    /// <returns>True for the Rich Text editor.</returns>
    public static bool IsRichText(string? editorAlias)
        => string.Equals(editorAlias, Constants.PropertyEditors.Aliases.RichText, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Reads stored text as JSON. The one place a stored value is parsed.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The parsed node, or null when the value is null or isn't JSON.</returns>
    public static JsonNode? ParseJsonOrNull(string? stored)
    {
        if (stored is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(stored);
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON (plain text, or markup that was never wrapped): callers take null as "nothing to read".
            return null;
        }
    }

    /// <summary>
    /// Gets the markup of a stored Rich Text value, which is a <c>{ markup, blocks }</c> JSON object.
    /// A value that isn't one is taken to be markup already. Call it for a Rich Text field only.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The markup, or null when the value is null.</returns>
    public static string? MarkupOf(string? stored)
        => stored is null
            ? null
            : ParseJsonOrNull(stored) is JsonObject value && value["markup"] is JsonValue markup && markup.TryGetValue<string>(out var text)
                ? text
                : stored;

    /// <summary>
    /// Gets the text of a stored Rich Text value: its markup with the tags dropped and spaces collapsed.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The plain text, or an empty string when the value is null.</returns>
    public static string PlainTextOf(string? stored)
        => Whitespace().Replace(WebUtility.HtmlDecode(HtmlTag().Replace(MarkupOf(stored) ?? string.Empty, " ")), " ").Trim();

    /// <summary>
    /// Gets the keys of the blocks embedded in a stored Rich Text value's markup.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The block keys.</returns>
    public static IReadOnlySet<string> BlockKeysOf(string? stored)
        => BlockKey().Matches(MarkupOf(stored) ?? string.Empty)
            .Select(m => m.Groups["key"].Value.ToLowerInvariant())
            .ToHashSet();

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex HtmlTag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex("<umb-rte-block(?:-inline)?\\b[^>]*?\\bdata-content-key\\s*=\\s*\"(?<key>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex BlockKey();
}
