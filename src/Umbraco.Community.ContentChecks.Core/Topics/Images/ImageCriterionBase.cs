using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Shared shape of the Images criteria: each picks the images that have its problem.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class ImageCriterionBase<TConfig> : ContentCheckListCriterionBase<ImageItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    protected sealed override string Noun => "image(s)";

    /// <inheritdoc />
    protected sealed override string NothingToJudge => "The page has no images.";

    /// <inheritdoc />
    protected sealed override ContentCheckTarget ToTarget(ImageItem item)
        => new() { Element = item.Element.ToTargetElement() };
}
