using Umbraco.Cms.Core.Models;

namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// Builds the <see cref="CheckSummary"/> of a document from its live checks and stored results.
/// </summary>
internal interface IContentCheckSummaryBuilder
{
    /// <summary>
    /// Builds the summary for a document.
    /// </summary>
    /// <param name="content">The document.</param>
    /// <param name="culture">The culture, or <c>null</c> for invariant.</param>
    /// <param name="segment">The segment, or <c>null</c> for none.</param>
    /// <param name="currentUserKey">The user the publish-blocking answer is resolved for, or <c>null</c> if there isn't one.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The summary.</returns>
    Task<CheckSummary> BuildAsync(
        IContent content, string? culture, string? segment, Guid? currentUserKey, CancellationToken cancellationToken);
}
