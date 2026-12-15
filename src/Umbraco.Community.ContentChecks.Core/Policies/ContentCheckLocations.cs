using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// How a stored result is matched to a live check, shared by the publish gate, the summary and the
/// stored-results report so they can't drift apart: one location key, one live-level collapse and
/// one reading of "missed a fail-closed check".
/// </summary>
internal static class ContentCheckLocations
{
    /// <summary>
    /// A stable, order-sensitive key for a location path — <see cref="ContentCheckLocationStep"/>
    /// is a plain class with no structural equality of its own.
    /// </summary>
    /// <param name="path">The location's steps.</param>
    /// <returns>A key for the path.</returns>
    public static string PathKey(IEnumerable<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));

    /// <summary>
    /// The live checks by (path key, check key). A check reached through more than one policy match
    /// at one location collapses to the one with the highest <see cref="RequirementLevel"/>, ranked
    /// by <see cref="LevelRank"/> and not by the enum's underlying values.
    /// </summary>
    /// <param name="targets">The resolved targets.</param>
    /// <returns>The live checks by location.</returns>
    public static Dictionary<(string PathKey, Guid CheckKey), ResolvedContentCheck> CollapseLiveChecks(
        IEnumerable<ContentCheckResolvedTarget> targets) =>
        targets
            .SelectMany(target => target.PolicyMatches
                .SelectMany(m => m.Checks)
                .Select(check => (PathKey: PathKey(target.Path), Check: check)))
            .GroupBy(x => (x.PathKey, x.Check.CheckKey))
            .ToDictionary(g => g.Key, g => g.Select(x => x.Check).MinBy(c => LevelRank(c.RequirementLevel))!);

    /// <summary>
    /// Mandatory sorts before Recommended before Optional.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <returns>A rank, lowest first.</returns>
    public static int LevelRank(RequirementLevel level) => level switch
    {
        RequirementLevel.Mandatory => 0,
        RequirementLevel.Recommended => 1,
        _ => 2,
    };

    /// <summary>
    /// Pairs every live check, per target and policy match (not collapsed), with the stored result
    /// that still matches the content as it stands, if any. Only a result whose stamp equals
    /// <paramref name="currentStamp"/> is trusted (a null stamp matches a null stamp); a stale result
    /// counts as no result at all.
    /// </summary>
    /// <param name="targets">The resolved targets.</param>
    /// <param name="storedResults">The stored results.</param>
    /// <param name="currentStamp">The stamp of the content as saved now.</param>
    /// <returns>One entry per live check, in target order.</returns>
    public static List<ReconciledCheck> Reconcile(
        IEnumerable<ContentCheckResolvedTarget> targets,
        IEnumerable<ContentCheckStoredResult> storedResults,
        string? currentStamp)
    {
        var freshByLocation = storedResults
            .Where(r => r.ContentStamp == currentStamp)
            .ToLookup(r => (PathKey(r.Path), r.CheckKey));

        // Keyed by CheckKey, not CheckTypeAlias: two checks can run the same check type at the same
        // location with different config, and the alias alone can't tell them apart.
        return targets
            .SelectMany(target =>
            {
                var pathKey = PathKey(target.Path);
                return target.PolicyMatches
                    .SelectMany(m => m.Checks)
                    .Select(check => new ReconciledCheck(check, freshByLocation[(pathKey, check.CheckKey)].FirstOrDefault()));
            })
            .ToList();
    }

    /// <summary>
    /// A live check and its fresh stored result, if any.
    /// </summary>
    /// <param name="Check">The live check.</param>
    /// <param name="Fresh">The stored result that still matches the content as it stands, or <c>null</c>.</param>
    internal sealed record ReconciledCheck(ResolvedContentCheck Check, ContentCheckStoredResult? Fresh)
    {
        /// <summary>
        /// Gets a value indicating whether the check is fail-closed and has no fresh result, or a fresh
        /// <see cref="ContentCheckStatus.NotEvaluated"/> one.
        /// </summary>
        public bool IsMissedFailClosed =>
            Check.NotEvaluatedPolicy == ContentCheckNotEvaluatedPolicy.FailClosed
            && (Fresh is null || Fresh.Result.Status == ContentCheckStatus.NotEvaluated);

        /// <summary>
        /// Gets a value indicating whether the fresh result was skipped (short-circuited).
        /// </summary>
        public bool IsSkipped =>
            Fresh?.Result is { Status: ContentCheckStatus.NotEvaluated, NotEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited };
    }
}
