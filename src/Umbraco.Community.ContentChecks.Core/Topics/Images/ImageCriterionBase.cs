using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Shared shape of the Images criteria: each picks the images that have its problem and this class
/// turns them into one result, <see cref="ContentCheckStatus.NotApplicable"/> when the page has no
/// images and <see cref="ContentCheckStatus.Pass"/> when none has the problem.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class ImageCriterionBase<TConfig> : ContentCheckCriterionBase<ImageItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    public sealed override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<ImageItem> items,
        TConfig config,
        ContentCheckCriterionContext context)
    {
        if (items.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, "The page has no images.")];
        }

        var found = FindProblems(items, config, context);
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {items.Count} image(s) has this problem.")];
        }

        return
        [
            Result(
                DefaultStatus,
                $"{found.Count} of {items.Count} image(s): {Problem(config)}",
                Instruction(found.Count),
                found.Select(i => new ContentCheckTarget { Element = i.Element.ToTargetElement() }).ToList()),
        ];
    }

    /// <summary>
    /// Finds the images that have this criterion's problem.
    /// </summary>
    /// <param name="items">Every image on the page.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <param name="context">What is known about the content being checked.</param>
    /// <returns>The images with the problem, in page order.</returns>
    protected abstract IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items,
        TConfig config,
        ContentCheckCriterionContext context);

    /// <summary>
    /// Says what is wrong, for the technical message. Follows "2 of 5 image(s): ".
    /// </summary>
    /// <param name="config">The criterion's settings.</param>
    /// <returns>The problem, as a sentence ending in a full stop.</returns>
    protected abstract string Problem(TConfig config);

    /// <summary>
    /// Tells the editor what to do, in plain words.
    /// </summary>
    /// <param name="count">How many images have the problem.</param>
    /// <returns>The instruction.</returns>
    protected abstract string Instruction(int count);

    private ContentCheckCriterionResult Result(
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
