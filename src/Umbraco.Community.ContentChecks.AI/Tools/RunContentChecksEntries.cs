using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// One check result within a run_content_checks report. An agent fixes it by passing
/// <see cref="Path"/>, <see cref="Culture"/> and <see cref="Segment"/> to <c>set_umbraco_content_value</c>
/// (or <c>clear_umbraco_content_value</c>) along with the content key, as <c>key</c>.
/// </summary>
/// <param name="CheckKey">The check's own key, stable across runs.</param>
/// <param name="CheckName">The check's display name.</param>
/// <param name="CheckTypeAlias">The alias of the check type that ran.</param>
/// <param name="RequirementLevel">Mandatory, Recommended or Optional.</param>
/// <param name="Status">Pass, Warn, Fail, NotEvaluated or NotApplicable.</param>
/// <param name="Message">The technical line.</param>
/// <param name="Instruction">What to do about it, in plain words, when the check says.</param>
/// <param name="Guidance">Reference text such as the rubric the content was judged against.</param>
/// <param name="NotEvaluatedReason">For a NotEvaluated result, ShortCircuited (skipped until a blocking check passes) or Error (the check broke).</param>
/// <param name="Score">A continuous score, for checks that produce one.</param>
/// <param name="Threshold">The threshold the score was judged against.</param>
/// <param name="Path">Where to edit, in the shape the edit tools take. <c>null</c> when the result is about the whole page, or about a block with no single property to name.</param>
/// <param name="Culture">The culture to pass to the edit tool, or <c>null</c>.</param>
/// <param name="Segment">The segment to pass to the edit tool, or <c>null</c>.</param>
/// <param name="BlockKey">The key of the innermost block the result is in, or <c>null</c> on the page itself. Not a path: use <see cref="Where"/> to find the block.</param>
/// <param name="Where">The tab, field and block names an editor sees, from the page down to the result (the same names as the results summary's where). For display only, never an edit target.</param>
internal record RunContentChecksEntry(
    Guid CheckKey,
    string CheckName,
    string CheckTypeAlias,
    string RequirementLevel,
    string Status,
    string Message,
    string? Instruction,
    string? Guidance,
    string? NotEvaluatedReason,
    double? Score,
    double? Threshold,
    IReadOnlyList<AgentPathSegment>? Path,
    string? Culture,
    string? Segment,
    Guid? BlockKey,
    IReadOnlyList<string> Where);

/// <summary>
/// Turns a report into the entries and counts the run_content_checks tool returns.
/// </summary>
internal static class RunContentChecksEntries
{
    /// <summary>The place a whole-page result gives in <c>where</c>.</summary>
    internal const string WholePage = "Whole page";

    /// <summary>
    /// Maps every report entry, one per property it targets (a result naming no property gives one).
    /// </summary>
    /// <param name="report">The run's report.</param>
    /// <param name="checkNameFor">Gives a check's display name from its key and type alias.</param>
    /// <param name="names">Gives the editor-facing names for a location, the lookup the results summary uses.</param>
    /// <param name="culture">The culture of the run, used for a result with no target of its own.</param>
    /// <param name="segment">The segment of the run, used for a result with no target of its own.</param>
    /// <returns>The entries.</returns>
    public static async Task<List<RunContentChecksEntry>> MapAsync(
        ContentCheckAggregateReport report,
        Func<Guid, string, string> checkNameFor,
        ContentCheckLocationNames names,
        string? culture,
        string? segment)
    {
        var entries = new List<RunContentChecksEntry>();
        foreach (var e in report.Entries)
        {
            var result = e.Entry.Result;
            var targets = result.Targets is { Count: > 0 } t
                ? t.DistinctBy(x => (x.PropertyAlias, x.Culture, x.Segment)).ToList()
                : [new ContentCheckTarget { Culture = culture, Segment = segment }];
            var checkName = checkNameFor(e.Entry.CheckKey, e.Entry.CheckTypeAlias);

            foreach (var target in targets)
            {
                // A whole-page result with no property is about the page itself, and says so; a
                // block-level one names its block.
                IReadOnlyList<string> where = string.IsNullOrWhiteSpace(target.PropertyAlias) && e.Path.Count == 0
                    ? [WholePage]
                    : (await names.DescribeAsync(e.Path, target)).Where;

                entries.Add(new RunContentChecksEntry(
                    CheckKey: e.Entry.CheckKey,
                    CheckName: checkName,
                    CheckTypeAlias: e.Entry.CheckTypeAlias,
                    RequirementLevel: e.Entry.RequirementLevel.ToString(),
                    Status: result.Status.ToString(),
                    Message: result.Message,
                    Instruction: result.Instruction,
                    Guidance: result.Guidance,
                    NotEvaluatedReason: result.NotEvaluatedReason?.ToString(),
                    Score: result.Score,
                    Threshold: result.Threshold,
                    Path: AgentPathSegment.Build(e.Path, target.PropertyAlias),
                    Culture: target.Culture,
                    Segment: target.Segment,
                    BlockKey: e.Path.Count > 0 ? e.Path[^1].ElementKey : null,
                    Where: where));
            }
        }

        return entries;
    }

    /// <summary>
    /// Counts the report's must-fix items and suggestions, one per check result, by the same rule the
    /// results summary uses.
    /// </summary>
    /// <param name="report">The run's report.</param>
    /// <returns>The two counts.</returns>
    public static (int MustFix, int Suggestions) Count(ContentCheckAggregateReport report) =>
        (
            report.Entries.Count(e => ContentCheckLocations.IsMustFix(e.Entry.Result.Status, e.Entry.RequirementLevel)),
            report.Entries.Count(e => ContentCheckLocations.IsSuggestion(e.Entry.Result.Status, e.Entry.RequirementLevel)));
}
