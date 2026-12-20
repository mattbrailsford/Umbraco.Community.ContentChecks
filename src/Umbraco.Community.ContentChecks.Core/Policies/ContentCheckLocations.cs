using Umbraco.Cms.Core.Models;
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
    /// Whether a status is an open problem: a warning or a failure.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>True for Warn or Fail.</returns>
    public static bool IsOpen(ContentCheckStatus status) => status is ContentCheckStatus.Warn or ContentCheckStatus.Fail;

    /// <summary>
    /// Whether a target names a field. An invariant field (null culture or segment) is named whatever
    /// culture or segment the check ran for; a variant one only by its own. Aliases and cultures ignore case.
    /// </summary>
    /// <param name="propertyAlias">The field's property alias.</param>
    /// <param name="fieldCulture">The field's culture, or null when it is invariant.</param>
    /// <param name="fieldSegment">The field's segment, or null when it has none.</param>
    /// <param name="fieldPath">The blocks leading to the field, outermost first.</param>
    /// <param name="targetPath">The blocks the target sits in.</param>
    /// <param name="target">The target.</param>
    /// <returns>True when the target names the field.</returns>
    public static bool NamesField(
        string propertyAlias,
        string? fieldCulture,
        string? fieldSegment,
        IReadOnlyList<ContentCheckLocationStep> fieldPath,
        IReadOnlyList<ContentCheckLocationStep> targetPath,
        ContentCheckTarget target)
        => string.Equals(target.PropertyAlias, propertyAlias, StringComparison.OrdinalIgnoreCase)
           && (fieldCulture is null || string.Equals(target.Culture, fieldCulture, StringComparison.OrdinalIgnoreCase))
           && (fieldSegment is null || string.Equals(target.Segment, fieldSegment, StringComparison.OrdinalIgnoreCase))
           && PathKey(targetPath) == PathKey(fieldPath);

    /// <summary>
    /// A stable, order-sensitive key for a location path — <see cref="ContentCheckLocationStep"/>
    /// is a plain class with no structural equality of its own.
    /// </summary>
    /// <param name="path">The location's steps.</param>
    /// <returns>A key for the path.</returns>
    public static string PathKey(IEnumerable<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));

    /// <summary>
    /// Whether the blocks in <paramref name="prefix"/> are the first blocks of <paramref name="path"/>,
    /// comparing each step's property and element, not the element alone.
    /// </summary>
    /// <param name="prefix">The shorter path.</param>
    /// <param name="path">The longer path.</param>
    /// <returns>True when <paramref name="path"/> starts with <paramref name="prefix"/>.</returns>
    public static bool IsPrefixOf(IReadOnlyList<ContentCheckLocationStep> prefix, IReadOnlyList<ContentCheckLocationStep> path)
        => prefix.Count <= path.Count && PathKey(prefix) == PathKey(path.Take(prefix.Count));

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
    /// Whether a result was skipped: not evaluated because an earlier check short-circuited the run.
    /// </summary>
    /// <param name="result">The result, if any.</param>
    /// <returns><c>true</c> when the result was short-circuited.</returns>
    public static bool IsSkipped(ContentCheckResult? result) =>
        result is { Status: ContentCheckStatus.NotEvaluated, NotEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited };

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
    /// Whether a result counts as failing for the publish gate: a real <see cref="ContentCheckStatus.Fail"/>,
    /// or a <see cref="ContentCheckStatus.NotEvaluated"/> one under a fail-closed check.
    /// </summary>
    /// <param name="status">The result's status.</param>
    /// <param name="notEvaluatedPolicy">The check's live not-evaluated policy.</param>
    /// <returns><c>true</c> if the gate treats the result as failing.</returns>
    public static bool CountsAsFailing(ContentCheckStatus status, ContentCheckNotEvaluatedPolicy notEvaluatedPolicy) =>
        status == ContentCheckStatus.Fail
        || (status == ContentCheckStatus.NotEvaluated && notEvaluatedPolicy == ContentCheckNotEvaluatedPolicy.FailClosed);

    /// <summary>
    /// Whether a result is a must-fix item: a failed Mandatory check.
    /// </summary>
    /// <param name="status">The result's status.</param>
    /// <param name="level">The check's live level.</param>
    /// <returns><c>true</c> for a must-fix item.</returns>
    public static bool IsMustFix(ContentCheckStatus status, RequirementLevel level) =>
        status == ContentCheckStatus.Fail && level == RequirementLevel.Mandatory;

    /// <summary>
    /// Whether a result is a suggestion: any warning, or a failed Recommended or Optional check.
    /// </summary>
    /// <param name="status">The result's status.</param>
    /// <param name="level">The check's live level.</param>
    /// <returns><c>true</c> for a suggestion.</returns>
    public static bool IsSuggestion(ContentCheckStatus status, RequirementLevel level) =>
        status == ContentCheckStatus.Warn
        || (status == ContentCheckStatus.Fail && level != RequirementLevel.Mandatory);

    /// <summary>
    /// The requirement levels, out of those of the failing results, at which the guard resolves
    /// <see cref="ContentCheckResponse.Block"/> for <paramref name="currentUserKey"/>. The guard is
    /// asked once per distinct level. Both the publish gate and the agent tool decide "blocked" with this.
    /// </summary>
    /// <param name="guardResolutionService">Resolves a level to a response.</param>
    /// <param name="content">The content being evaluated.</param>
    /// <param name="failingLevels">The levels of the failing results.</param>
    /// <param name="currentUserKey">The user the response is resolved for, or <c>null</c> if there isn't one.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The levels that block.</returns>
    public static async Task<HashSet<RequirementLevel>> BlockingLevelsAsync(
        IGuardResolutionService guardResolutionService,
        IContent content,
        IEnumerable<RequirementLevel> failingLevels,
        Guid? currentUserKey,
        CancellationToken cancellationToken)
    {
        var blocking = new HashSet<RequirementLevel>();
        foreach (var level in failingLevels.Distinct())
        {
            var response = await guardResolutionService.ResolveResponseAsync(content, level, currentUserKey, cancellationToken);
            if (response == ContentCheckResponse.Block)
            {
                blocking.Add(level);
            }
        }

        return blocking;
    }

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
            ContentCheckLocations.IsSkipped(Fresh?.Result);
    }
}
