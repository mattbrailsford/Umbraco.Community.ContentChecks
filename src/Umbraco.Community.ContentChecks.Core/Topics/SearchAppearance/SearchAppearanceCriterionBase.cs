using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Shared shape of the Search appearance criteria: the topic collects one item, so each criterion
/// judges that item.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class SearchAppearanceCriterionBase<TConfig> : ContentCheckCriterionBase<PageHeadItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<PageHeadItem> items,
        TConfig config,
        ContentCheckCriterionContext context)
        => [Judge(items[0], config, context)];

    /// <summary>
    /// Judges the page's head.
    /// </summary>
    /// <param name="item">What the head says.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <param name="context">What is known about the content being checked.</param>
    /// <returns>The criterion's result.</returns>
    protected abstract ContentCheckCriterionResult Judge(PageHeadItem item, TConfig config, ContentCheckCriterionContext context);

    /// <summary>
    /// Builds a result that points at head elements.
    /// </summary>
    /// <param name="message">The technical message.</param>
    /// <param name="instruction">What the editor should do.</param>
    /// <param name="elements">The elements the problem is in; none when the element is missing.</param>
    /// <returns>The result, with the criterion's default status.</returns>
    protected ContentCheckCriterionResult Problem(string message, string instruction, params ContentCheckTargetElement?[] elements)
        => Result(
            DefaultStatus,
            message,
            instruction,
            elements.OfType<ContentCheckTargetElement>().Select(e => new ContentCheckTarget { Element = e }).ToList());
}
