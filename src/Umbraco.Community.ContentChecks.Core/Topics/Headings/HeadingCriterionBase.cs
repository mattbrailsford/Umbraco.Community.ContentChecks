using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Shared shape of the Headings criteria: each picks the headings it judges, finds those with its
/// problem, and this class turns them into one result.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class HeadingCriterionBase<TConfig> : ContentCheckCriterionBase<HeadingItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<HeadingItem> items,
        TConfig config,
        ContentCheckCriterionContext context)
    {
        var judged = Judged(items);
        if (judged.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, NothingToJudge)];
        }

        var found = FindProblems(judged, config);
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {judged.Count} heading(s) has this problem.")];
        }

        return [Problem(DefaultStatus, found, config)];
    }

    /// <summary>
    /// Gets the sentence for when there is nothing for this criterion to judge.
    /// </summary>
    protected virtual string NothingToJudge => "The page has no headings.";

    /// <summary>
    /// Picks the items this criterion judges.
    /// </summary>
    /// <param name="items">Every heading and bold paragraph on the page, in page order.</param>
    /// <returns>The items to judge.</returns>
    protected abstract IReadOnlyList<HeadingItem> Judged(IReadOnlyList<HeadingItem> items);

    /// <summary>
    /// Finds the items that have this criterion's problem.
    /// </summary>
    /// <param name="judged">The items from <see cref="Judged"/>.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The items with the problem, in page order.</returns>
    protected abstract IReadOnlyList<HeadingItem> FindProblems(IReadOnlyList<HeadingItem> judged, TConfig config);

    /// <summary>
    /// Says what is wrong, for the technical message. Follows "2 heading(s): ".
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
    /// Builds a result for items that have the problem.
    /// </summary>
    /// <param name="status">The status to report.</param>
    /// <param name="found">The items with the problem.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The result, with one target per item.</returns>
    protected ContentCheckCriterionResult Problem(ContentCheckStatus status, IReadOnlyList<HeadingItem> found, TConfig config)
        => Result(
            status,
            $"{found.Count} heading(s): {Describe(config)}",
            Instruction(found.Count),
            found.Select(i => new ContentCheckTarget { Element = i.Element.ToTargetElement() }).ToList());

    /// <summary>
    /// Builds a result.
    /// </summary>
    /// <param name="status">The status to report.</param>
    /// <param name="message">The technical message.</param>
    /// <param name="instruction">What the editor should do.</param>
    /// <param name="targets">The places the problem is.</param>
    /// <returns>The result.</returns>
    protected ContentCheckCriterionResult Result(
        ContentCheckStatus status,
        string message,
        string? instruction = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => new()
        {
            Alias = Alias,
            Name = Name,
            Status = status,
            Message = message,
            Instruction = instruction,
            Targets = targets ?? [],
        };
}
