using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds the same alt text used on different images, which leaves them indistinguishable.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-repeated",
    "Not repeated",
    Description = "Different images don't share the same alt text.",
    Group = "altTextQuality",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn,
    DefaultOn = false)]
internal sealed class AltRepeatedCriterion : ImageCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
    {
        var repeated = items
            .Where(i => i.Alt.Length > 0)
            .GroupBy(i => i.Alt, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(i => i.Src).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .SelectMany(g => g)
            .ToHashSet();

        return items.Where(repeated.Contains).ToList();
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "alt text is shared with a different image.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => $"Give each of these {count} images its own description";
}
