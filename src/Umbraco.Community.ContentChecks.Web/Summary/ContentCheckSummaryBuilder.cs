using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <inheritdoc />
internal sealed class ContentCheckSummaryBuilder : IContentCheckSummaryBuilder
{
    private readonly IContentCheckResultService _resultService;
    private readonly IContentCheckResolutionService _resolutionService;
    private readonly IGuardResolutionService _guardResolutionService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ContentCheckElementSourceCollection _elementSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSummaryBuilder"/> class.
    /// </summary>
    /// <param name="resultService">The stored check results.</param>
    /// <param name="resolutionService">Resolves the live checks of a document.</param>
    /// <param name="guardResolutionService">Resolves whether a missed check blocks a user.</param>
    /// <param name="contentTypeService">Looks up tab, property and element type names.</param>
    /// <param name="dataTypeService">Reads block label templates from block configuration.</param>
    /// <param name="elementSources">Reads blocks out of a block property's value.</param>
    public ContentCheckSummaryBuilder(
        IContentCheckResultService resultService,
        IContentCheckResolutionService resolutionService,
        IGuardResolutionService guardResolutionService,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources)
    {
        _resultService = resultService;
        _resolutionService = resolutionService;
        _guardResolutionService = guardResolutionService;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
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
            .ToDictionary(g => g.Key, g => g.Select(x => x.Check).MinBy(c => LevelRank(c.RequirementLevel))!);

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
            .Select(r =>
            {
                var check = liveChecks[(PathKey(r.Path), r.CheckKey)];
                return (Result: r, Check: check, Level: check.RequirementLevel);
            })
            .ToList();

        var names = await CheckSummaryNames.CreateAsync(_contentTypeService, _dataTypeService, _elementSources, content);
        var mustFix = await RowsForAsync(
            names,
            rows.Where(x => x.Result.Result.Status == ContentCheckStatus.Fail && x.Level == RequirementLevel.Mandatory));
        var suggestions = await RowsForAsync(
            names,
            rows
                .Where(x => x.Result.Result.Status == ContentCheckStatus.Warn
                    || (x.Result.Result.Status == ContentCheckStatus.Fail && x.Level != RequirementLevel.Mandatory))
                .OrderBy(x => LevelRank(x.Level)));

        return new CheckSummary
        {
            State = CheckSummaryState.Checked,

            // EF Core round-trips DateTime columns with Kind = Unspecified; callers need UTC.
            CheckedAtUtc = DateTime.SpecifyKind(latest.RanAtUtc, DateTimeKind.Utc),
            IsStale = latest.ContentStamp != currentStamp,
            MustFix = mustFix,
            Suggestions = suggestions,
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

    private static async Task<List<CheckSummaryRow>> RowsForAsync(
        CheckSummaryNames names,
        IEnumerable<(ContentCheckStoredResult Result, ResolvedContentCheck Check, RequirementLevel Level)> rows)
    {
        var result = new List<CheckSummaryRow>();
        foreach (var (stored, check, _) in rows)
        {
            foreach (var finding in FindingsOf(stored, check))
            {
                result.Add(await RowForAsync(names, stored, finding));
            }
        }

        return result;
    }

    /// <summary>
    /// What one result says. A result is one finding today; reading it through this seam lets a later
    /// layer that yields several findings per result add rows without changing the row building.
    /// </summary>
    private static IEnumerable<Finding> FindingsOf(ContentCheckStoredResult stored, ResolvedContentCheck check)
    {
        yield return new Finding(
            Instruction: FirstNonBlank(stored.Result.Instruction, check.Name, check.CheckType.Name, check.CheckType.Alias)!,
            Guidance: stored.Result.Guidance,
            Targets: stored.Result.Targets ?? []);
    }

    private static async Task<CheckSummaryRow> RowForAsync(CheckSummaryNames names, ContentCheckStoredResult stored, Finding finding)
    {
        // A target with no property says nothing about where; a result with none is about the page.
        var places = new List<(CheckSummaryPlace Place, IReadOnlyList<string> Where)>();
        foreach (var target in finding.Targets.Where(t => !string.IsNullOrEmpty(t.PropertyAlias)))
        {
            places.Add(await names.DescribeAsync(stored.Path, target));
        }

        return new CheckSummaryRow
        {
            Key = stored.CheckKey.ToString(),
            CheckKey = stored.CheckKey,
            CheckTypeAlias = stored.CheckTypeAlias,
            Instruction = finding.Instruction,
            Guidance = string.IsNullOrWhiteSpace(finding.Guidance) ? null : finding.Guidance,
            Where = CommonPrefix(places.Select(p => p.Where).ToList()),
            Places = places.Select(p => p.Place).ToList(),
            IsWholePage = places.Count == 0,
        };
    }

    private static IReadOnlyList<string> CommonPrefix(IReadOnlyList<IReadOnlyList<string>> lists)
    {
        if (lists.Count == 0)
        {
            return [];
        }

        var prefix = lists[0].ToList();
        foreach (var list in lists.Skip(1))
        {
            var length = prefix.Zip(list).TakeWhile(pair => pair.First == pair.Second).Count();
            prefix.RemoveRange(length, prefix.Count - length);
        }

        return prefix;
    }

    private static string? FirstNonBlank(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private sealed record Finding(string Instruction, string? Guidance, IReadOnlyList<ContentCheckTarget> Targets);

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

    /// <summary>
    /// Identifies a location by its steps, so results, live checks and snapshots can be matched.
    /// </summary>
    /// <param name="path">The location's steps.</param>
    /// <returns>A key for the path.</returns>
    internal static string PathKey(IEnumerable<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));
}
