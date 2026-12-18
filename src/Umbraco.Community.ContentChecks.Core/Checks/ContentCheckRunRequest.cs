namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// A request to run a set of resolved checks against one content snapshot.
/// </summary>
public sealed class ContentCheckRunRequest
{
    /// <summary>
    /// The content being evaluated.
    /// </summary>
    public required IContentCheckSnapshot Content { get; init; }

    /// <summary>
    /// The culture being evaluated, or <c>null</c> for an invariant run.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// The segment being evaluated, or <c>null</c> for an unsegmented run.
    /// </summary>
    public string? Segment { get; init; }

    /// <summary>
    /// The checks to run.
    /// </summary>
    public required IReadOnlyList<ResolvedContentCheck> Checks { get; init; }

    /// <summary>
    /// <c>true</c> for a trial run, such as re-checking a suggested value in memory. It only skips
    /// publishing <see cref="ContentCheckReportCompletedNotification"/>; the result cache is still
    /// used when the snapshot has a <see cref="IContentCheckSnapshot.ContentStamp"/>, so to avoid
    /// the cache too the caller's snapshot must have a <c>null</c> content stamp.
    /// </summary>
    internal bool IsTrial { get; init; }
}
