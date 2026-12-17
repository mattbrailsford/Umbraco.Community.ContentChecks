using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds images with no <c>alt</c> attribute that are not marked presentational.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-present",
    "Alt text present",
    Description = "Every image has an alt attribute, or is marked as decorative.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class AltPresentCriterion : ImageCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
        => items.Where(IsProblem).ToList();

    /// <summary>
    /// Gets a value indicating whether the image has no <c>alt</c> and is not marked presentational.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns><c>true</c> when this criterion reports the image.</returns>
    internal static bool IsProblem(ImageItem image) => !image.HasAlt && !image.IsPresentational;

    /// <inheritdoc />
    protected override string Describe(object config) => "no alt attribute and not marked as presentational.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Describe this image for people who can't see it, or mark it as decorative"
            : $"Describe these {count} images for people who can't see them, or mark them as decorative";
}
