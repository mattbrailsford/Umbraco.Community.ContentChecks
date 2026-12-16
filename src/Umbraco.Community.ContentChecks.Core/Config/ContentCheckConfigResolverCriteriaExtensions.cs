using System.Text.Json;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Reads a criterion's settings out of a topic's stored config.
/// </summary>
internal static class ContentCheckConfigResolverCriteriaExtensions
{
    private const string CriteriaKey = "criteria";
    private const string EnabledKey = "enabled";

    /// <summary>
    /// Binds the <c>criteria.&lt;alias&gt;</c> block to the criterion's typed settings. A missing block,
    /// a missing field, or no config at all takes the criterion's defaults.
    /// </summary>
    /// <param name="resolver">The config resolver.</param>
    /// <param name="criterion">The criterion.</param>
    /// <param name="config">The topic's stored config, or <c>null</c>.</param>
    /// <returns>Whether the criterion is on, and its settings (an instance of its config type).</returns>
    public static (bool Enabled, object Settings) ResolveCriterion(
        this IContentCheckConfigResolver resolver,
        IContentCheckCriterion criterion,
        JsonElement? config)
    {
        if (config is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty(CriteriaKey, out var criteria)
            && criteria.ValueKind == JsonValueKind.Object
            && criteria.TryGetProperty(criterion.Alias, out var block)
            && block.ValueKind == JsonValueKind.Object)
        {
            var enabled = block.TryGetProperty(EnabledKey, out var flag)
                && flag.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? flag.GetBoolean()
                    : criterion.DefaultOn;

            var settings = resolver.ResolveModel(criterion.ConfigType, block)
                ?? Activator.CreateInstance(criterion.ConfigType)!;
            return (enabled, settings);
        }

        return (criterion.DefaultOn, Activator.CreateInstance(criterion.ConfigType)!);
    }
}
