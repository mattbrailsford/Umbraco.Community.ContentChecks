using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Shared shape of the Link targets criteria: each looks at the targets it can judge and this class
/// turns the ones in the wrong state into one result, <see cref="ContentCheckStatus.NotApplicable"/>
/// when there is nothing to judge and <see cref="ContentCheckStatus.Pass"/> when none has the problem.
/// </summary>
internal abstract class LinkTargetCriterionBase : ContentCheckCriterionBase<LinkTargetItem, object>
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<LinkTargetItem> items,
        object config,
        ContentCheckCriterionContext context)
    {
        var judged = items.Where(Judges).ToList();
        if (judged.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, "There are no links to pages or media to judge.")];
        }

        var found = judged.Where(i => i.State == ProblemState).ToList();
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {judged.Count} link target(s) has this problem.")];
        }

        return
        [
            Result(
                DefaultStatus,
                $"{found.Count} of {judged.Count} link target(s) {Problem}",
                Instruction(found.Count),
                found.Select(i => i.ToTarget()).ToList()),
        ];
    }

    /// <summary>
    /// Gets the state that is this criterion's problem.
    /// </summary>
    protected abstract LinkTargetState ProblemState { get; }

    /// <summary>
    /// Gets what is wrong, for the technical message. Follows "2 of 5 link target(s) ".
    /// </summary>
    protected abstract string Problem { get; }

    /// <summary>
    /// Says whether this criterion can judge the target. Targets that don't exist are judged by
    /// <c>target-exists</c> only.
    /// </summary>
    /// <param name="item">The target.</param>
    /// <returns>Whether it is judged.</returns>
    protected virtual bool Judges(LinkTargetItem item) => item.State != LinkTargetState.Missing;

    /// <summary>
    /// Tells the editor what to do, in plain words.
    /// </summary>
    /// <param name="count">How many targets have the problem.</param>
    /// <returns>The instruction.</returns>
    protected abstract string Instruction(int count);
}
