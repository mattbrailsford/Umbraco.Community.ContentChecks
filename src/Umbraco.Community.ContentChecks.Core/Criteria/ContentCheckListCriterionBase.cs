using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// Shared shape of criteria that judge a list of items: the derived class picks the items it judges
/// and finds those with its problem, and this class turns them into one result with one target per
/// item, <see cref="ContentCheckStatus.NotApplicable"/> when there is nothing to judge and
/// <see cref="ContentCheckStatus.Pass"/> when none has the problem.
/// </summary>
/// <typeparam name="TItem">The type of item the topic collects.</typeparam>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class ContentCheckListCriterionBase<TItem, TConfig> : ContentCheckCriterionBase<TItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<TItem> items,
        TConfig config,
        ContentCheckCriterionContext context)
    {
        var judged = Judged(items);
        if (judged.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, NothingToJudge)];
        }

        var found = FindProblems(judged, config, context);
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {judged.Count} {Noun} has this problem.")];
        }

        return
        [
            Result(
                DefaultStatus,
                Summary(found.Count, judged.Count, config),
                Instruction(found.Count),
                found.Select(ToTarget).ToList()),
        ];
    }

    /// <summary>
    /// Gets what one item is called in messages, with its plural in brackets, such as <c>image(s)</c>.
    /// </summary>
    protected abstract string Noun { get; }

    /// <summary>
    /// Gets the sentence for when there is nothing for this criterion to judge.
    /// </summary>
    protected abstract string NothingToJudge { get; }

    /// <summary>
    /// Picks the items this criterion judges. By default every item.
    /// </summary>
    /// <param name="items">Every item the topic collected, in page order.</param>
    /// <returns>The items to judge.</returns>
    protected virtual IReadOnlyList<TItem> Judged(IReadOnlyList<TItem> items) => items;

    /// <summary>
    /// Finds the items that have this criterion's problem.
    /// </summary>
    /// <param name="judged">The items from <see cref="Judged"/>.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <param name="context">What is known about the content being checked.</param>
    /// <returns>The items with the problem, in page order.</returns>
    protected abstract IReadOnlyList<TItem> FindProblems(
        IReadOnlyList<TItem> judged,
        TConfig config,
        ContentCheckCriterionContext context);

    /// <summary>
    /// Says what is wrong, for the technical message. Follows the count prefix that `Summary` builds.
    /// </summary>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The problem, as a sentence ending in a full stop.</returns>
    protected abstract string Describe(TConfig config);

    /// <summary>
    /// Tells the editor what to do, in plain words.
    /// </summary>
    /// <param name="count">How many items have the problem.</param>
    /// <returns>The instruction.</returns>
    protected abstract string Instruction(int count);

    /// <summary>
    /// Gets the place in the content an item points at.
    /// </summary>
    /// <param name="item">An item with the problem.</param>
    /// <returns>The target.</returns>
    protected abstract ContentCheckTarget ToTarget(TItem item);

    /// <summary>
    /// Builds the technical message for items that have the problem.
    /// </summary>
    /// <param name="found">How many items have the problem.</param>
    /// <param name="judged">How many items were judged.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The message.</returns>
    protected virtual string Summary(int found, int judged, TConfig config)
        => $"{found} of {judged} {Noun}: {Describe(config)}";
}
