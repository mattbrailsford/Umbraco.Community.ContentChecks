using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Shared shape of the Links criteria: each finds the links that have its problem and this class
/// turns them into one result, <see cref="ContentCheckStatus.NotApplicable"/> when there are no links
/// to judge and <see cref="ContentCheckStatus.Pass"/> when none has the problem.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class LinkCriterionBase<TConfig> : ContentCheckCriterionBase<LinkItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<LinkItem> items,
        TConfig config,
        ContentCheckCriterionContext context)
    {
        var judged = Judged(items);
        if (judged.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, "The page has no links.")];
        }

        var found = FindProblems(judged, config, context);
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {judged.Count} link(s) has this problem.")];
        }

        return
        [
            Result(
                DefaultStatus,
                $"{found.Count} of {judged.Count} link(s): {Problem(config)}",
                Instruction(found.Count),
                found.Select(i => new ContentCheckTarget { Element = i.Element.ToTargetElement() }).ToList()),
        ];
    }

    /// <summary>
    /// Picks the links this criterion judges. By default the anchors that have an <c>href</c>.
    /// </summary>
    /// <param name="items">Every anchor on the page, in page order.</param>
    /// <returns>The links to judge.</returns>
    protected virtual IReadOnlyList<LinkItem> Judged(IReadOnlyList<LinkItem> items)
        => items.Where(i => i.HasHref).ToList();

    /// <summary>
    /// Finds the links that have this criterion's problem.
    /// </summary>
    /// <param name="judged">The links from <see cref="Judged"/>.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <param name="context">What is known about the content being checked.</param>
    /// <returns>The links with the problem, in page order.</returns>
    protected abstract IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged,
        TConfig config,
        ContentCheckCriterionContext context);

    /// <summary>
    /// Says what is wrong, for the technical message. Follows "2 of 5 link(s): ".
    /// </summary>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The problem, as a sentence ending in a full stop.</returns>
    protected abstract string Problem(TConfig config);

    /// <summary>
    /// Tells the editor what to do, in plain words.
    /// </summary>
    /// <param name="count">How many links have the problem.</param>
    /// <returns>The instruction.</returns>
    protected abstract string Instruction(int count);
}
