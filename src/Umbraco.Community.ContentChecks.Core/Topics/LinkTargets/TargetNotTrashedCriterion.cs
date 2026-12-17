using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Finds links to a page or media item that is in the recycle bin.
/// </summary>
[ContentCheckCriterion(
    "link-targets",
    "target-not-trashed",
    "Target not in the recycle bin",
    Description = "No picked or linked page or media item is in the recycle bin.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class TargetNotTrashedCriterion : LinkTargetCriterionBase
{
    /// <inheritdoc />
    protected override LinkTargetState ProblemState => LinkTargetState.Trashed;

    /// <inheritdoc />
    protected override string Describe(object config) => "are in the recycle bin.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Pick another page or media item, or restore this one from the recycle bin"
            : $"Pick other pages or media items, or restore these {count} from the recycle bin";
}
