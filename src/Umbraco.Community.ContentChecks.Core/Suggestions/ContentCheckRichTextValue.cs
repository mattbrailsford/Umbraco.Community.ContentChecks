using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Reads a Rich Text field's stored value: its markup, and the keys of the blocks embedded in it.
/// </summary>
internal static partial class ContentCheckRichTextValue
{
    /// <summary>
    /// Gets the markup of a stored Rich Text value, which is a <c>{ markup, blocks }</c> JSON object.
    /// A value that isn't one is taken to be markup already.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The markup, or null when the value is null.</returns>
    public static string? MarkupOf(string? stored)
    {
        if (stored is null)
        {
            return null;
        }

        try
        {
            return JsonNode.Parse(stored) is JsonObject value && value["markup"] is JsonValue markup && markup.TryGetValue<string>(out var text)
                ? text
                : stored;
        }
        catch (System.Text.Json.JsonException)
        {
            return stored;
        }
    }

    /// <summary>
    /// Gets the keys of the blocks embedded in a stored Rich Text value's markup.
    /// </summary>
    /// <param name="stored">The stored value.</param>
    /// <returns>The block keys.</returns>
    public static IReadOnlySet<string> BlockKeysOf(string? stored)
        => BlockKey().Matches(MarkupOf(stored) ?? string.Empty)
            .Select(m => m.Groups["key"].Value.ToLowerInvariant())
            .ToHashSet();

    [GeneratedRegex("<umb-rte-block(?:-inline)?\\b[^>]*?\\bdata-content-key\\s*=\\s*\"(?<key>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex BlockKey();
}
