using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Finds links to a page or media item that no longer exists.
/// </summary>
[ContentCheckCriterion(
    "link-targets",
    "target-exists",
    "Target exists",
    Description = "Every picked or linked page or media item still exists.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class TargetExistsCriterion : LinkTargetCriterionBase
{
    /// <inheritdoc />
    protected override LinkTargetState ProblemState => LinkTargetState.Missing;

    /// <inheritdoc />
    protected override string Describe(object config) => "no longer exist.";

    /// <inheritdoc />
    protected override IReadOnlyList<LinkTargetItem> Judged(IReadOnlyList<LinkTargetItem> items) => items;

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Pick another page or media item, or remove this link, because what it points at was deleted"
            : $"Pick other pages or media items, or remove these {count} links, because what they point at was deleted";
}
