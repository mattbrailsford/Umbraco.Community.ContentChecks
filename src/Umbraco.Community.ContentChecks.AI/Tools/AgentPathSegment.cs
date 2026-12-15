using System.Text.Json.Serialization;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// One segment of a property path, in the exact JSON shape Umbraco.AI's
/// <c>set_umbraco_content_value</c> and <c>clear_umbraco_content_value</c> take: exactly one of
/// <c>alias</c> or <c>blockKey</c> is present. The shape is matched here, not referenced, so this
/// package takes on no Umbraco.AI type for it.
/// </summary>
/// <param name="Alias">A property alias, or <c>null</c> for a block segment.</param>
/// <param name="BlockKey">A block's content key (or its settings key, to reach a settings property), or <c>null</c> for an alias segment.</param>
internal sealed record AgentPathSegment(
    [property: JsonPropertyName("alias"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Alias,
    [property: JsonPropertyName("blockKey"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Guid? BlockKey)
{
    /// <summary>
    /// Builds the path an edit tool takes for a property at a location: each step contributes its
    /// property alias then the element's key, and the property itself comes last. A Block Grid area
    /// block needs no area segment, and a settings element is reached by its own key.
    /// </summary>
    /// <param name="steps">The root-to-here chain of containing elements. Empty for the root item.</param>
    /// <param name="propertyAlias">The property the result concerns, or <c>null</c> when it concerns the whole item.</param>
    /// <returns>The path, or <c>null</c> when it can't end with an alias (a whole item, or a block with no property).</returns>
    internal static IReadOnlyList<AgentPathSegment>? Build(
        IReadOnlyList<ContentCheckLocationStep> steps, string? propertyAlias)
    {
        if (string.IsNullOrWhiteSpace(propertyAlias))
        {
            return null;
        }

        var path = new List<AgentPathSegment>();
        foreach (var step in steps)
        {
            path.Add(new AgentPathSegment(step.PropertyAlias, null));
            path.Add(new AgentPathSegment(null, step.ElementKey));
        }

        path.Add(new AgentPathSegment(propertyAlias, null));
        return path;
    }
}
