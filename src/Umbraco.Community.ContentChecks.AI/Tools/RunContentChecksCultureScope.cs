using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Tells which results of a culture's run belong to that culture alone and which are shared by every
/// culture, so a page's shared results are reported and counted once. The rule: a result is shared only
/// when it has no block path and every target is a top-level page property that does not vary by culture.
/// Results inside blocks (block fields can vary by culture even under an invariant block property) and
/// whole-page results (no property) count per culture. A target's own culture is not used: checks stamp
/// the run's culture on every target, invariant ones included.
/// </summary>
internal static class RunContentChecksCultureScope
{
    private static bool IsSharedProperty(IContent content, string alias) =>
        content.Properties.FirstOrDefault(p => string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase))
            is { } property && !property.PropertyType.VariesByCulture();

    /// <summary>
    /// The report without the results shared by every culture.
    /// </summary>
    /// <param name="content">The checked page.</param>
    /// <param name="report">One culture's report.</param>
    /// <returns>The report with only that culture's own results.</returns>
    public static ContentCheckAggregateReport WithoutShared(IContent content, ContentCheckAggregateReport report) =>
        Partition(content, report).Own;

    /// <summary>
    /// Splits a report into the results shared by every culture and the culture's own.
    /// </summary>
    /// <param name="content">The checked page.</param>
    /// <param name="report">One culture's report.</param>
    /// <returns>The shared results and the culture's own, as two reports.</returns>
    public static (ContentCheckAggregateReport Shared, ContentCheckAggregateReport Own) Partition(
        IContent content, ContentCheckAggregateReport report)
    {
        var lookup = report.Entries.ToLookup(e => IsShared(content, e));
        return (With(report, lookup[true]), With(report, lookup[false]));
    }

    private static ContentCheckAggregateReport With(ContentCheckAggregateReport report, IEnumerable<ContentCheckAggregateReportEntry> entries) =>
        new()
        {
            ContentKey = report.ContentKey,
            ContentStamp = report.ContentStamp,
            RanAtUtc = report.RanAtUtc,
            Entries = entries.ToList(),
        };

    // Shared only with no block path and every target a top-level property that doesn't vary by culture.
    private static bool IsShared(IContent content, ContentCheckAggregateReportEntry entry)
    {
        var targets = entry.Entry.Result.Targets ?? [];
        return entry.Path.Count == 0
            && targets.Count > 0
            && targets.All(t => !string.IsNullOrWhiteSpace(t.PropertyAlias) && IsSharedProperty(content, t.PropertyAlias));
    }
}
