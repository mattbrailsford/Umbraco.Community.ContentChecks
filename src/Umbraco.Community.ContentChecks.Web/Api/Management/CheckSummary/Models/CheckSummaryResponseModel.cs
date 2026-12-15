using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Web.Summary;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;

/// <summary>
/// A page's check results at a glance: what to fix, what to consider, and how many passed.
/// </summary>
public class CheckSummaryResponseModel
{
    /// <summary>
    /// The state the summary is in: no checks apply, never checked, or checked.
    /// </summary>
    public CheckSummaryState State { get; set; }

    /// <summary>
    /// When the latest live-matched result ran (UTC), or <c>null</c> when there is none.
    /// </summary>
    public DateTime? CheckedAtUtc { get; set; }

    /// <summary>
    /// Whether the document changed since the latest live-matched result ran.
    /// </summary>
    public bool IsStale { get; set; }

    /// <summary>
    /// The failures of Mandatory checks.
    /// </summary>
    [Required]
    public IReadOnlyList<CheckSummaryItemResponseModel> MustFix { get; set; } = [];

    /// <summary>
    /// The failures of Recommended and Optional checks, and every warning, most important first.
    /// </summary>
    [Required]
    public IReadOnlyList<CheckSummaryItemResponseModel> Suggestions { get; set; } = [];

    /// <summary>
    /// The number of passed and not-applicable results.
    /// </summary>
    public int PassedCount { get; set; }

    /// <summary>
    /// The number of results that could not be evaluated (errored, or a dependency failed). These never appear in a list.
    /// </summary>
    public int NotEvaluatedCount { get; set; }

    /// <summary>
    /// The number of results skipped because a blocking check failed. They run once the must-fix items are fixed.
    /// </summary>
    public int SkippedCount { get; set; }

    /// <summary>
    /// The number of skipped results that are Mandatory checks (a subset of <c>SkippedCount</c>).
    /// </summary>
    public int SkippedMandatoryCount { get; set; }

    /// <summary>
    /// Whether publishing is blocked for the current user because a fail-closed check has no usable result.
    /// </summary>
    public bool BlocksPublish { get; set; }

    /// <summary>
    /// Whether publishing is blocked because a fail-closed check was skipped.
    /// </summary>
    public bool BlocksPublishFromSkipped { get; set; }

    /// <summary>
    /// Whether publishing is blocked because a fail-closed check couldn't be evaluated or has no fresh result.
    /// </summary>
    public bool BlocksPublishFromNotEvaluated { get; set; }

    /// <summary>
    /// The number of live-matched stored results (not rows).
    /// </summary>
    public int TotalCount { get; set; }

    /// <summary>
    /// Whether the current user may start a run on this content item (Update permission on it).
    /// A user without it can still read the summary.
    /// </summary>
    public bool CanRun { get; set; }
}
