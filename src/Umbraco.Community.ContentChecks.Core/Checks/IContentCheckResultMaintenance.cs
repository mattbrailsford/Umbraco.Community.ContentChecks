namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Housekeeping on stored results that the package's own handlers need but consumers shouldn't call,
/// so it stays off the public <see cref="IContentCheckResultService"/>. Implemented by the same
/// service, so only the service touches the repository.
/// </summary>
internal interface IContentCheckResultMaintenance
{
    /// <summary>
    /// Deletes every stored result for a culture, across all content.
    /// </summary>
    /// <param name="culture">The culture's ISO code.</param>
    /// <param name="cancellationToken">A token to cancel the delete.</param>
    /// <returns>A task that completes once the results are gone.</returns>
    Task DeleteByCultureAsync(string culture, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes every stored result for the given content, whatever the culture or segment.
    /// </summary>
    /// <param name="contentKeys">The keys of the content whose results to delete.</param>
    /// <param name="cancellationToken">A token to cancel the delete.</param>
    /// <returns>A task that completes once the results are gone.</returns>
    Task DeleteByContentKeysAsync(IReadOnlyCollection<Guid> contentKeys, CancellationToken cancellationToken = default);
}
