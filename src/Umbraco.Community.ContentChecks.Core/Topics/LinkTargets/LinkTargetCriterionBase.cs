using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Shared shape of the Broken links criteria: each judges the targets it can and flags those in the
/// state that is its problem. By default targets that don't exist are left to <c>target-exists</c>.
/// </summary>
internal abstract class LinkTargetCriterionBase : ContentCheckListCriterionBase<LinkTargetItem, object>
{
    /// <summary>
    /// Gets the state that is this criterion's problem.
    /// </summary>
    protected abstract LinkTargetState ProblemState { get; }

    /// <inheritdoc />
    protected sealed override string Noun => "link target(s)";

    /// <inheritdoc />
    protected sealed override string NothingToJudge => "There are no links to pages or media to judge.";

    /// <inheritdoc />
    protected override IReadOnlyList<LinkTargetItem> Judged(IReadOnlyList<LinkTargetItem> items)
        => items.Where(i => i.State != LinkTargetState.Missing).ToList();

    /// <inheritdoc />
    protected sealed override IReadOnlyList<LinkTargetItem> FindProblems(
        IReadOnlyList<LinkTargetItem> judged,
        object config,
        ContentCheckCriterionContext context)
        => judged.Where(i => i.State == ProblemState).ToList();

    /// <inheritdoc />
    protected sealed override ContentCheckTarget ToTarget(LinkTargetItem item) => item.ToTarget();

    /// <inheritdoc />
    protected sealed override string Summary(int found, int judged, object config)
        => $"{found} of {judged} {Noun} {Describe(config)}";
}
