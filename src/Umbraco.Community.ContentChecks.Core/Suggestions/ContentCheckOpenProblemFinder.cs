using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Finds the open problems that name one field: from the stored results when the field's value is
/// the saved one, otherwise by running the checks on the value in memory.
/// </summary>
internal sealed class ContentCheckOpenProblemFinder
{
    private readonly ContentCheckResolutionService _resolutionService;
    private readonly IContentCheckRunner _runner;
    private readonly IContentCheckResultService _resultService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckOpenProblemFinder"/> class.
    /// </summary>
    /// <param name="resolutionService">Resolves the page's checks, with or without a value override.</param>
    /// <param name="runner">Runs the checks.</param>
    /// <param name="resultService">Reads the stored results.</param>
    public ContentCheckOpenProblemFinder(
        ContentCheckResolutionService resolutionService,
        IContentCheckRunner runner,
        IContentCheckResultService resultService)
    {
        _resolutionService = resolutionService;
        _runner = runner;
        _resultService = resultService;
    }

    /// <summary>
    /// Finds a field's open problems, most important first.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="field">The field, as located.</param>
    /// <param name="path">The blocks leading to the field, outermost first.</param>
    /// <param name="valueOverride">The top-level value the checks run on when it isn't the saved one.</param>
    /// <param name="isSavedValue">True when the value is the saved one, so stored results can be used.</param>
    /// <param name="culture">The culture asked for, or null.</param>
    /// <param name="segment">The segment asked for, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The open problems, ordered Mandatory, Recommended, Optional.</returns>
    public async Task<IReadOnlyList<ContentCheckOpenProblem>> FindProblemsAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        ContentCheckValueOverride valueOverride,
        bool isSavedValue,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
    {
        var problems = isSavedValue
            ? await FromStoredResultsAsync(page, field, path, culture, segment, cancellationToken)
            : null;

        // Never checked, or checked before the last save: stored results can't be trusted.
        problems ??= (await TrialRunAsync(page, field, path, valueOverride, culture, segment, _ => true, cancellationToken)).ToList();

        return problems
            .OrderBy(p => ContentCheckLocations.LevelRank(p.RequirementLevel))
            .ToList();
    }

    private async Task<List<ContentCheckOpenProblem>?> FromStoredResultsAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
    {
        var currentStamp = new ContentCheckSnapshot(page).ContentStamp;
        var stored = (await _resultService.GetByContentKeyAsync(page.Key, culture, segment, cancellationToken))
            .Where(r => r.ContentStamp == currentStamp)
            .ToList();
        if (stored.Count == 0)
        {
            return null;
        }

        // The live level is used, never a stored one, and a result whose check is gone is dropped.
        var targets = await _resolutionService.ResolveAsync(page, culture, segment, cancellationToken);
        var liveChecks = ContentCheckLocations.CollapseLiveChecks(targets);

        var problems = new List<ContentCheckOpenProblem>();
        foreach (var result in stored)
        {
            if (liveChecks.TryGetValue((ContentCheckLocations.PathKey(result.Path), result.CheckKey), out var check))
            {
                problems.AddRange(ProblemsOf(
                    field,
                    path,
                    result.Path,
                    result.CheckKey,
                    result.CheckTypeAlias,
                    check.RequirementLevel,
                    check.Name,
                    check.CheckType.Name,
                    result.Result,
                    check.CheckType is IMarkupContentCheck));
            }
        }

        return problems;
    }

    /// <summary>
    /// Re-checks a value that was written for the field: runs every Free check on it, plus the Metered
    /// checks that were failing before, in memory. Markup checks are left out, and the result cache,
    /// storage and the report notification are never touched.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="field">The field, as located in the new value.</param>
    /// <param name="path">The blocks leading to the field, outermost first.</param>
    /// <param name="valueOverride">The new top-level value.</param>
    /// <param name="culture">The culture asked for, or null.</param>
    /// <param name="segment">The segment asked for, or null.</param>
    /// <param name="failingCheckKeys">The keys of the checks that were failing before; their Metered ones run again.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What is still open on the field.</returns>
    public Task<IReadOnlyList<ContentCheckOpenProblem>> ReCheckAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        ContentCheckValueOverride valueOverride,
        string? culture,
        string? segment,
        IReadOnlySet<Guid> failingCheckKeys,
        CancellationToken cancellationToken)
        => TrialRunAsync(
            page,
            field,
            path,
            valueOverride,
            culture,
            segment,
            check => check.CheckType.Cost == ContentCheckCost.Free || failingCheckKeys.Contains(check.CheckKey),
            cancellationToken);

    private async Task<IReadOnlyList<ContentCheckOpenProblem>> TrialRunAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        ContentCheckValueOverride valueOverride,
        string? culture,
        string? segment,
        Func<ResolvedContentCheck, bool> include,
        CancellationToken cancellationToken)
    {
        var targets = await _resolutionService.ResolveWithOverrideAsync(page, valueOverride, culture, segment, cancellationToken);

        var problems = new List<ContentCheckOpenProblem>();
        foreach (var target in targets)
        {
            // Only the page, the blocks above the field and the field's own block can name it; a
            // page-level criterion can reach into a block, a sibling block never can.
            if (!IsPrefixOf(target.Path, path))
            {
                continue;
            }

            // A markup check reads the saved page's HTML, so it can't judge a value that isn't saved.
            var checks = target.PolicyMatches
                .SelectMany(m => m.Checks)
                .Where(c => c.CheckType is not IMarkupContentCheck && include(c))
                .ToList();
            if (checks.Count == 0)
            {
                continue;
            }

            var report = await _runner.RunAsync(
                new ContentCheckRunRequest
                {
                    Content = target.Snapshot,
                    Culture = culture,
                    Segment = segment,
                    Checks = checks,
                    IsTrial = true,
                },
                cancellationToken);

            foreach (var entry in report.Entries)
            {
                var check = checks.First(c => c.CheckKey == entry.CheckKey);
                problems.AddRange(ProblemsOf(
                    field, path, target.Path, entry.CheckKey, entry.CheckTypeAlias, entry.RequirementLevel, check.Name, check.CheckType.Name, entry.Result, isPageHtml: false));
            }
        }

        return problems;
    }

    // A result with criteria is one finding per criterion that isn't Pass or NotApplicable; one
    // without is a single finding. A criterion's targets may name their own block path.
    private static IEnumerable<ContentCheckOpenProblem> ProblemsOf(
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> fieldPath,
        IReadOnlyList<ContentCheckLocationStep> resultPath,
        Guid checkKey,
        string checkTypeAlias,
        RequirementLevel level,
        string? checkName,
        string checkTypeName,
        ContentCheckResult result,
        bool isPageHtml)
    {
        if (result.Criteria is { } criteria)
        {
            foreach (var criterion in criteria.Where(c => IsOpen(c.Status)))
            {
                if (criterion.Targets.Any(t => NamesField(field, fieldPath, t.Path ?? resultPath, t)))
                {
                    var instruction = FirstNonBlank(criterion.Instruction, criterion.Name, criterion.Alias)!;
                    yield return new ContentCheckOpenProblem(
                        field.PropertyAlias, field.Culture, field.Segment, checkKey, checkTypeAlias, instruction, level, fieldPath, isPageHtml, criterion.Alias);
                }
            }

            yield break;
        }

        if (IsOpen(result.Status) && (result.Targets ?? []).Any(t => NamesField(field, fieldPath, resultPath, t)))
        {
            var instruction = FirstNonBlank(result.Instruction, checkName, checkTypeName, checkTypeAlias)!;
            yield return new ContentCheckOpenProblem(
                field.PropertyAlias, field.Culture, field.Segment, checkKey, checkTypeAlias, instruction, level, fieldPath, isPageHtml);
        }
    }

    private static bool IsPrefixOf(IReadOnlyList<ContentCheckLocationStep> prefix, IReadOnlyList<ContentCheckLocationStep> path)
        => prefix.Count <= path.Count && prefix.Select((step, i) => step.ElementKey == path[i].ElementKey).All(same => same);

    private static bool IsOpen(ContentCheckStatus status) => status is ContentCheckStatus.Warn or ContentCheckStatus.Fail;

    // An invariant field is named whatever culture or segment the check ran for; a variant one only by its own.
    private static bool NamesField(
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> fieldPath,
        IReadOnlyList<ContentCheckLocationStep> targetPath,
        ContentCheckTarget target)
        => string.Equals(target.PropertyAlias, field.PropertyAlias, StringComparison.OrdinalIgnoreCase)
           && (field.Culture is null || string.Equals(target.Culture, field.Culture, StringComparison.OrdinalIgnoreCase))
           && (field.Segment is null || string.Equals(target.Segment, field.Segment, StringComparison.OrdinalIgnoreCase))
           && ContentCheckLocations.PathKey(targetPath) == ContentCheckLocations.PathKey(fieldPath);

    private static string? FirstNonBlank(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
