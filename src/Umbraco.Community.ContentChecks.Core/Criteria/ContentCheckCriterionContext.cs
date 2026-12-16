using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// What a criterion may know about the content being checked, besides the items it judges.
/// </summary>
/// <remarks>
/// Carries the phrase lists, so a criterion matching phrases needs nothing injected.
/// </remarks>
internal sealed class ContentCheckCriterionContext
{
    /// <summary>
    /// The key of the content item being checked.
    /// </summary>
    public required Guid ContentKey { get; init; }

    /// <summary>
    /// The culture being checked, or <c>null</c> for an invariant check.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// The segment being checked, or <c>null</c> for an unsegmented check.
    /// </summary>
    public string? Segment { get; init; }

    /// <summary>
    /// The phrase lists to match against, for the culture being checked.
    /// </summary>
    public required IContentCheckPhraseLists PhraseLists { get; init; }
}
