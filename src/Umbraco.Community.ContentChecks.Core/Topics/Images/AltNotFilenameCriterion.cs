using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds alt text that is the image's file name, or looks like one.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-not-filename",
    "Not a file name",
    Description = "Alt text describes the image instead of repeating its file name.",
    Group = "altTextQuality",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed partial class AltNotFilenameCriterion : ImageCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
        => items.Where(i => i.Alt.Length > 0
            && (string.Equals(i.Alt, i.FileName, StringComparison.OrdinalIgnoreCase) || ImageExtension().IsMatch(i.Alt))).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "alt text is a file name.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Replace this image's file name with a description of what it shows"
            : $"Replace the file names on these {count} images with descriptions of what they show";

    [GeneratedRegex(@"\.(jpe?g|png|gif|webp|svg|avif)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ImageExtension();
}
