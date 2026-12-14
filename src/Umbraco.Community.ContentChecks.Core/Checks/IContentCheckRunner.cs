namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Runs a set of resolved checks against one content snapshot and returns a report. Deliberately
/// scoped to "one snapshot, one set of resolved checks, one report" — element-type cascading and
/// composition resolution call this once per discovered snapshot and aggregate; this runner
/// never needs to know that layer exists.
/// </summary>
public interface IContentCheckRunner
{
    /// <summary>
    /// Runs the given checks against the given content.
    /// </summary>
    /// <param name="request">The checks to run and the content to run them against.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The resulting report.</returns>
    Task<ContentCheckReport> RunAsync(ContentCheckRunRequest request, CancellationToken cancellationToken);
}
