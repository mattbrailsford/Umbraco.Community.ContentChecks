using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds an image that is the only content of a link and has empty alt text, which leaves the link nameless.
/// </summary>
[ContentCheckCriterion(
    "images",
    "linked-image-alt",
    "Linked images described",
    Description = "An image that is the only content of a link has alt text saying where the link goes.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class LinkedImageAltCriterion : ImageCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
        => items.Where(i => i.IsOnlyChildOfLink && i.HasAlt && i.Alt.Length == 0).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "the only content of a link, with empty alt text.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Describe where this image's link goes"
            : $"Describe where the links on these {count} images go";
}
