using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <inheritdoc />
internal sealed class ContentCheckSummaryBuilder : IContentCheckSummaryBuilder
{
    private readonly IContentCheckResultService _resultService;
    private readonly IContentCheckResolutionService _resolutionService;
    private readonly IGuardResolutionService _guardResolutionService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSummaryBuilder"/> class.
    /// </summary>
    /// <param name="resultService">The stored check results.</param>
    /// <param name="resolutionService">Resolves the live checks of a document.</param>
    /// <param name="guardResolutionService">Resolves whether a missed check blocks a user.</param>
    public ContentCheckSummaryBuilder(
        IContentCheckResultService resultService,
        IContentCheckResolutionService resolutionService,
        IGuardResolutionService guardResolutionService)
    {
        _resultService = resultService;
        _resolutionService = resolutionService;
        _guardResolutionService = guardResolutionService;
    }

    /// <inheritdoc />
    public async Task<CheckSummary> BuildAsync(
        IContent content, string? culture, string? segment, Guid? currentUserKey, CancellationToken cancellationToken)
    {
        var targets = await _resolutionService.ResolveAsync(content, culture, segment, cancellationToken);
        var storedResults = await _resultService.GetByContentKeyAsync(content.Key, culture, segment, cancellationToken);

        // The live level is used, never a stored one, so a policy edit shows without a re-run. A check
        // reached through more than one policy match collapses to its highest level, as the report does.
        // Compared by LevelRank, not by the enum's underlying values.
        var liveChecks = targets
            .SelectMany(target => target.PolicyMatches
                .SelectMany(m => m.Checks)
                .Select(check => (PathKey: PathKey(target.Path), Check: check)))
            .GroupBy(x => (x.PathKey, x.Check.CheckKey))
            .ToDictionary(g => g.Key, g => g.Select(x => x.Check.RequirementLevel).MinBy(LevelRank));

        // The stamp of the content as saved now, as the publish gate takes it. Not read from a root
        // target: none exists when every policy sits on block element types.
        var currentStamp = new ContentCheckSnapshot(content).ContentStamp;

        if (liveChecks.Count == 0)
        {
            return new CheckSummary { State = CheckSummaryState.NoChecks };
        }

        // A stored result whose (path, check) is no longer live is dropped.
        var matched = storedResults
            .Where(r => liveChecks.ContainsKey((PathKey(r.Path), r.CheckKey)))
            .ToList();

        if (matched.Count == 0)
        {
            return new CheckSummary
            {
                State = CheckSummaryState.NeverChecked,
                BlocksPublish = await BlocksPublishAsync(content, targets, matched, currentStamp, currentUserKey, cancellationToken),
            };
        }

        var latest = matched.MaxBy(r => r.RanAtUtc)!;

        var rows = matched
            .Select(r => (Result: r, Level: liveChecks[(PathKey(r.Path), r.CheckKey)]))
            .ToList();

        return new CheckSummary
        {
            State = CheckSummaryState.Checked,

            // EF Core round-trips DateTime columns with Kind = Unspecified; callers need UTC.
            CheckedAtUtc = DateTime.SpecifyKind(latest.RanAtUtc, DateTimeKind.Utc),
            IsStale = latest.ContentStamp != currentStamp,
            MustFix = RowsFor(rows.Where(x => x.Result.Result.Status == ContentCheckStatus.Fail && x.Level == RequirementLevel.Mandatory)),
            Suggestions = RowsFor(rows
                .Where(x => x.Result.Result.Status == ContentCheckStatus.Warn
                    || (x.Result.Result.Status == ContentCheckStatus.Fail && x.Level != RequirementLevel.Mandatory))
                .OrderBy(x => LevelRank(x.Level))),
            PassedCount = matched.Count(r => r.Result.Status is ContentCheckStatus.Pass or ContentCheckStatus.NotApplicable),
            NotEvaluatedCount = matched.Count(r => r.Result.Status == ContentCheckStatus.NotEvaluated),
            TotalCount = matched.Count,
            BlocksPublish = await BlocksPublishAsync(content, targets, matched, currentStamp, currentUserKey, cancellationToken),
        };
    }

    /// <summary>
    /// Mandatory sorts before Recommended before Optional. Spelled out so the order doesn't depend on
    /// the enum's underlying values.
    /// </summary>
    private static int LevelRank(RequirementLevel level) => level switch
    {
        RequirementLevel.Mandatory => 0,
        RequirementLevel.Recommended => 1,
        _ => 2,
    };

    private static List<CheckSummaryRow> RowsFor(IEnumerable<(ContentCheckStoredResult Result, RequirementLevel Level)> rows) =>
        rows.Select(x => new CheckSummaryRow
        {
            Key = x.Result.CheckKey.ToString(),
            CheckKey = x.Result.CheckKey,
            CheckTypeAlias = x.Result.CheckTypeAlias,
        }).ToList();

    /// <summary>
    /// True when a fail-closed live check is not evaluated, or has no fresh result, and the guard
    /// resolves Block for that check's level and this user. Real failures don't count here, and the
    /// guard rules aren't re-derived: <see cref="IGuardResolutionService"/> answers.
    /// </summary>
    private async Task<bool> BlocksPublishAsync(
        IContent content,
        IReadOnlyList<ContentCheckResolvedTarget> targets,
        IReadOnlyList<ContentCheckStoredResult> matched,
        string? currentStamp,
        Guid? currentUserKey,
        CancellationToken cancellationToken)
    {
        var byLocation = matched.ToLookup(r => (PathKey(r.Path), r.CheckKey));

        foreach (var target in targets)
        {
            var pathKey = PathKey(target.Path);
            foreach (var check in target.PolicyMatches.SelectMany(m => m.Checks))
            {
                if (check.NotEvaluatedPolicy != ContentCheckNotEvaluatedPolicy.FailClosed)
                {
                    continue;
                }

                var results = byLocation[(pathKey, check.CheckKey)].ToList();
                var fresh = results.Where(r => currentStamp is not null && r.ContentStamp == currentStamp).ToList();
                var notEvaluated = results.Any(r => r.Result.Status == ContentCheckStatus.NotEvaluated);
                if (!notEvaluated && fresh.Count > 0)
                {
                    continue;
                }

                var response = await _guardResolutionService.ResolveResponseAsync(
                    content, check.RequirementLevel, currentUserKey, cancellationToken);
                if (response == ContentCheckResponse.Block)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static string PathKey(IReadOnlyList<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));
}
