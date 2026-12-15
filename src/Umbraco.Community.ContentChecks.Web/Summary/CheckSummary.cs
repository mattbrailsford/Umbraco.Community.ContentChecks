namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// A page's check results at a glance: what to fix, what to consider, and how many passed.
/// </summary>
public sealed class CheckSummary
{
    /// <summary>
    /// Gets the state the summary is in.
    /// </summary>
    public required CheckSummaryState State { get; init; }

    /// <summary>
    /// Gets when the latest live-matched result ran (UTC), or <c>null</c> when there is none.
    /// </summary>
    public DateTime? CheckedAtUtc { get; init; }

    /// <summary>
    /// Gets a value indicating whether the document changed since the latest live-matched result ran.
    /// </summary>
    public bool IsStale { get; init; }

    /// <summary>
    /// Gets the failures of Mandatory checks.
    /// </summary>
    public IReadOnlyList<CheckSummaryRow> MustFix { get; init; } = [];

    /// <summary>
    /// Gets the failures of Recommended and Optional checks, and every warning, most important first.
    /// </summary>
    public IReadOnlyList<CheckSummaryRow> Suggestions { get; init; } = [];

    /// <summary>
    /// Gets the number of passed and not-applicable results.
    /// </summary>
    public int PassedCount { get; init; }

    /// <summary>
    /// Gets the number of results that could not be evaluated (the check errored or a dependency
    /// failed). These never appear in a list. Results skipped because a blocking check failed are
    /// counted in <see cref="SkippedCount"/> instead.
    /// </summary>
    public int NotEvaluatedCount { get; init; }

    /// <summary>
    /// Gets the number of results skipped because a blocking check failed. They run once the
    /// must-fix items are fixed.
    /// </summary>
    public int SkippedCount { get; init; }

    /// <summary>
    /// Gets the number of skipped results whose live level is Mandatory (a subset of <see cref="SkippedCount"/>).
    /// </summary>
    public int SkippedMandatoryCount { get; init; }

    /// <summary>
    /// Gets a value indicating whether publishing is blocked for the current user because a
    /// fail-closed check has no usable result. Always the OR of the two cause flags below.
    /// </summary>
    public bool BlocksPublish { get; init; }

    /// <summary>
    /// Gets a value indicating whether a blocking fail-closed check is blocked because it was skipped
    /// (so the skipped line is the one that says publishing is blocked).
    /// </summary>
    public bool BlocksPublishFromSkipped { get; init; }

    /// <summary>
    /// Gets a value indicating whether a blocking fail-closed check is blocked for any other reason: it
    /// errored, a dependency failed, or it has no fresh result.
    /// </summary>
    public bool BlocksPublishFromNotEvaluated { get; init; }

    /// <summary>
    /// Gets the number of live-matched stored results (not rows).
    /// </summary>
    public int TotalCount { get; init; }
}
