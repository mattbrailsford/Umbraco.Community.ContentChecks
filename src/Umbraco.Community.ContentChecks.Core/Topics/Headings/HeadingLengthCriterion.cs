using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds headings that are too long to scan.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "heading-length",
    "Length",
    Description = "Headings are short enough to scan.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class HeadingLengthCriterion : HeadingCriterionBase<HeadingLengthCriterion.Settings>
{
    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> Judged(IReadOnlyList<HeadingItem> items)
        => items.Where(i => !i.IsFake).ToList();

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> FindProblems(IReadOnlyList<HeadingItem> judged, Settings config, ContentCheckCriterionContext context)
        => judged.Where(i => i.Text.Length > config.Max).ToList();

    /// <inheritdoc />
    protected override string Describe(Settings config) => $"the heading is longer than {config.Max} characters.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1 ? "Shorten this heading" : $"Shorten these {count} headings";

    /// <summary>
    /// The settings of <see cref="HeadingLengthCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the most characters a heading should have.
        /// </summary>
        [ContentCheckField(Label = "Maximum length", Description = "Headings longer than this many characters are flagged.")]
        [Range(1, 1000)]
        public int Max { get; set; } = 120;
    }
}
