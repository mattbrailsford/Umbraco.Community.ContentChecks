using Umbraco.Cms.Core.Models;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Tells whether any guard covers a content item, using the same guard selection as
/// <see cref="IGuardResolutionService"/>. Lets a caller tell "no guard, nothing blocks" from
/// "a guard exists and doesn't block this user", which the guard resolution alone can't.
/// </summary>
internal interface IGuardCoverage
{
    /// <summary>
    /// Whether a guard applies to <paramref name="content"/>.
    /// </summary>
    /// <param name="content">The content being evaluated.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><c>true</c> if a guard's start node covers the content.</returns>
    Task<bool> HasGuardAsync(IContent content, CancellationToken cancellationToken = default);
}
