using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds alt text that is a placeholder word, or a camera's file name such as <c>DSC_1234</c>.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-not-placeholder",
    "Not a placeholder",
    Description = "Alt text says something about the image, not just \"image\" or a camera name.",
    Group = "altTextQuality",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed partial class AltNotPlaceholderCriterion : ImageCriterionBase<object>
{
    private const string ListName = "altTextPlaceholder";

    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
    {
        var placeholders = context.PhraseLists.Get(ListName, context.Culture);
        return items.Where(i => i.Alt.Length > 0 && (placeholders.Contains(i.Alt) || CameraName().IsMatch(i.Alt))).ToList();
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "alt text is a placeholder or a camera name.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Describe what this image shows instead of using a placeholder"
            : $"Describe what these {count} images show instead of using placeholders";

    [GeneratedRegex(@"^(DSC[NF]?|IMG|PXL|MVIMG|SAM)[_ -]?\d{3,}([_ -]\d+)*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CameraName();
}
