using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// Helpers for the location steps the summary matches results, live checks and snapshots by.
/// </summary>
internal static class CheckSummaryPaths
{
    /// <summary>
    /// Identifies a location by its steps, so results, live checks and snapshots can be matched.
    /// </summary>
    /// <param name="path">The location's steps.</param>
    /// <returns>A key for the path.</returns>
    public static string Key(IEnumerable<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));
}
