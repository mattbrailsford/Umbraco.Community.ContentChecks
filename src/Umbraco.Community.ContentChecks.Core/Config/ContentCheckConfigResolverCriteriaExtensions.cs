using System.Text.Json;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Reads a criterion's settings out of a topic's stored config.
/// </summary>
internal static class ContentCheckConfigResolverCriteriaExtensions
{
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
        if (ContentCheckCriterionBlock.TryGet(config, criterion, out var block, out var enabled))
        {
            var settings = resolver.ResolveModel(criterion.ConfigType, block)
                ?? Activator.CreateInstance(criterion.ConfigType)!;
            return (enabled, settings);
        }

        return (criterion.DefaultOn, Activator.CreateInstance(criterion.ConfigType)!);
    }
}
