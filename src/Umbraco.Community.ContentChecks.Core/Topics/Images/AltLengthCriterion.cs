using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds non-empty alt text that is too short to describe an image, or too long to be read comfortably.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-length",
    "Length",
    Description = "Alt text is neither too short to be useful nor too long to read comfortably.",
    Group = "altTextQuality",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class AltLengthCriterion : ImageCriterionBase<AltLengthCriterion.Settings>
{
    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, Settings config, ContentCheckCriterionContext context)
        => items.Where(i => i.Alt.Length > 0 && (i.Alt.Length < config.Min || i.Alt.Length > config.Max)).ToList();

    /// <inheritdoc />
    protected override string Describe(Settings config)
        => $"alt text is shorter than {config.Min} or longer than {config.Max} characters.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Make this image's description a more useful length"
            : $"Make the descriptions of these {count} images a more useful length";

    /// <summary>
    /// The settings of <see cref="AltLengthCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the fewest characters alt text should have.
        /// </summary>
        [ContentCheckField(Label = "Minimum length", Description = "Alt text shorter than this many characters is flagged.")]
        [Range(1, 1000)]
        public int Min { get; set; } = 10;

        /// <summary>
        /// Gets or sets the most characters alt text should have.
        /// </summary>
        [ContentCheckField(Label = "Maximum length", Description = "Alt text longer than this many characters is flagged.")]
        [Range(1, 1000)]
        public int Max { get; set; } = 150;
    }
}
