using Umbraco.Cms.Core.Composing;
using Umbraco.Community.ContentChecks.Core.Config;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// What every check declares about itself, regardless of what it evaluates. Metadata only — no
/// <c>EvaluateAsync</c> here, since a property check and a markup check take different input
/// shapes (see <see cref="IPropertyContentCheck"/>/<see cref="IMarkupContentCheck"/>) and
/// shouldn't share one signature. A bare <see cref="IContentCheck"/> describes something but
/// can't run anything; nobody implements this interface directly — see
/// <see cref="ContentCheckMetadataBase{TConfig}"/>.
/// </summary>
public interface IContentCheck : IDiscoverable
{
    /// <summary>
    /// The unique, code-registered identifier of the check.
    /// </summary>
    string Alias { get; }

    /// <summary>
    /// The display name of the check.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// The description of what this check evaluates.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// The name of the Umbraco backoffice icon shown beside the check, or <c>null</c> to get the
    /// default check icon. A default member, so checks written before it existed keep compiling.
    /// </summary>
    string? Icon => null;

    /// <summary>
    /// Whether running the check is metered. What the runner orders and short-circuits on.
    /// </summary>
    ContentCheckCost Cost { get; }

    /// <summary>
    /// Whether the check's output is reproducible. What the result cache and the UI's trust
    /// disclosure key off.
    /// </summary>
    ContentCheckKind Kind { get; }

    /// <summary>
    /// The type that represents the check's configuration. Returns <c>null</c> if the check
    /// takes no configuration.
    /// </summary>
    Type? ConfigType { get; }

    /// <summary>
    /// Gets the configuration schema for UI rendering.
    /// </summary>
    /// <returns>The schema, or <c>null</c> if the check takes no configuration.</returns>
    ContentCheckConfigSchema? GetConfigSchema();

    /// <summary>
    /// The instruction an editor gets when this check fails and the config states none, for a check
    /// that words its instruction itself. Lets a caller show what will be asked without running the
    /// check.
    /// </summary>
    /// <param name="config">The check's config.</param>
    /// <returns>The default instruction, or <c>null</c> when the check words its own at run time.</returns>
    string? GetDefaultInstruction(ContentCheckConfig config) => null;

    /// <summary>
    /// As <see cref="GetDefaultInstruction(ContentCheckConfig)"/>, for a caller that can look up a
    /// property's editor-facing name (from the content type the check applies to), so a check that
    /// names a property can word it as it does when it runs.
    /// </summary>
    /// <param name="config">The check's config.</param>
    /// <param name="getPropertyName">Gets a property's display name by alias, or <c>null</c> when unknown.</param>
    /// <returns>The default instruction, or <c>null</c> when the check words its own at run time.</returns>
    string? GetDefaultInstruction(ContentCheckConfig config, Func<string, string?> getPropertyName)
        => GetDefaultInstruction(config);
}
