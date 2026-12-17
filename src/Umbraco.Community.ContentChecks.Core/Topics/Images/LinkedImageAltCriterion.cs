using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds an image marked decorative (empty alt text) that is the only content of a link, which leaves the link nameless. A missing alt attribute is <c>alt-present</c>'s to report.
/// </summary>
[ContentCheckCriterion(
    "images",
    "linked-image-alt",
    "Linked images described",
    Description = "An image that is the only content of a link isn't marked decorative, so the link has a name.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class LinkedImageAltCriterion : ImageCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
        => items.Where(IsProblem).ToList();

    /// <summary>
    /// Gets a value indicating whether the image is marked decorative and is the only content of a link.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns><c>true</c> when this criterion reports the image.</returns>
    internal static bool IsProblem(ImageItem image) => image.IsOnlyChildOfLink && image.HasAlt && image.Alt.Length == 0;

    /// <inheritdoc />
    protected override string Describe(object config) => "the only content of a link, with empty alt text.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Describe where this image's link goes"
            : $"Describe where the links on these {count} images go";
}
