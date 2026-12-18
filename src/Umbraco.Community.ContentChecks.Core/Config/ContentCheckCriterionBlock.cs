using System.Text.Json;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Finds a criterion's block (<c>criteria.&lt;alias&gt;</c>) in a topic's stored config and decides
/// whether the criterion is on. The one place that knows that layout, for the run-time resolver and
/// the save-time validator.
/// </summary>
internal static class ContentCheckCriterionBlock
{
    /// <summary>The config property holding every criterion's block.</summary>
    public const string CriteriaKey = "criteria";

    /// <summary>The property in a block that switches the criterion on or off.</summary>
    public const string EnabledKey = "enabled";

    /// <summary>
    /// Gets the dotted key prefix of a criterion's fields, <c>criteria.&lt;alias&gt;.</c>.
    /// </summary>
    /// <param name="criterionAlias">The criterion's alias.</param>
    /// <returns>The prefix, ending in a dot.</returns>
    public static string KeyPrefix(string criterionAlias) => $"{CriteriaKey}.{criterionAlias}.";

    /// <summary>
    /// Looks up the criterion's block.
    /// </summary>
    /// <param name="config">The topic's stored config, or <c>null</c>.</param>
    /// <param name="criterion">The criterion.</param>
    /// <param name="block">The block, when there is one.</param>
    /// <param name="enabled">Whether the criterion is on: the block's flag, else the criterion's default.</param>
    /// <returns><c>true</c> when the config holds a block for the criterion.</returns>
    public static bool TryGet(JsonElement? config, IContentCheckCriterion criterion, out JsonElement block, out bool enabled)
    {
        block = default;
        enabled = criterion.DefaultOn;

        if (config is not { ValueKind: JsonValueKind.Object } root
            || !root.TryGetProperty(CriteriaKey, out var criteria)
            || criteria.ValueKind != JsonValueKind.Object
            || !criteria.TryGetProperty(criterion.Alias, out block)
            || block.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (block.TryGetProperty(EnabledKey, out var flag) && flag.ValueKind is JsonValueKind.True or JsonValueKind.False)
        {
            enabled = flag.GetBoolean();
        }

        return true;
    }
}
