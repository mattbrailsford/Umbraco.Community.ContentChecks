using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Resolves a page's targets as if one top-level property held a trial value, for re-checking a
/// suggestion in memory. The default <see cref="IContentCheckResolutionService"/> also implements it.
/// </summary>
internal interface IContentCheckOverrideResolutionService
{
    /// <summary>
    /// Resolves like <see cref="IContentCheckResolutionService.ResolveAsync"/>, but reads
    /// <paramref name="valueOverride"/> in place of the saved value of one top-level property: for
    /// the root snapshot, and for the blocks cascaded from the new value. Every snapshot reports no
    /// content stamp, so the result cache is skipped. Reads and writes no stored result.
    /// </summary>
    /// <param name="content">The saved page.</param>
    /// <param name="valueOverride">The trial value, or null to resolve the saved page as it is.</param>
    /// <param name="culture">The culture to resolve for, or null.</param>
    /// <param name="segment">The segment to resolve for, or null.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The resolved targets.</returns>
    Task<IReadOnlyList<ContentCheckResolvedTarget>> ResolveWithOverrideAsync(
        IContent content,
        ContentCheckValueOverride? valueOverride,
        string? culture = null,
        string? segment = null,
        CancellationToken cancellationToken = default);
}
