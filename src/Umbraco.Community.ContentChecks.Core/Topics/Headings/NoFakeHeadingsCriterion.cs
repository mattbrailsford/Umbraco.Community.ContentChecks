using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds short paragraphs made only of bold text, which look like headings but aren't.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "no-fake-headings",
    "No fake headings",
    Description = "Headings are real headings, not short bold paragraphs.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class NoFakeHeadingsCriterion : HeadingCriterionBase<NoFakeHeadingsCriterion.Settings>
{
    /// <inheritdoc />
    protected override string NothingToJudge => "The content area has no bold-only paragraphs.";

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> Judged(IReadOnlyList<HeadingItem> items)
        => items.Where(i => i.IsFake && i.Element.InContentArea).ToList();

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> FindProblems(IReadOnlyList<HeadingItem> judged, Settings config, ContentCheckCriterionContext context)
        => judged.Where(i => i.Text.Length > 0 && i.Text.Length <= config.Max).ToList();

    /// <inheritdoc />
    protected override string Describe(Settings config)
        => $"the paragraph is only bold text of {config.Max} characters or fewer, so it looks like a heading.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Make this bold line a real heading"
            : $"Make these {count} bold lines real headings";

    /// <summary>
    /// The settings of <see cref="NoFakeHeadingsCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the most characters a bold-only paragraph can have and still be flagged.
        /// </summary>
        [ContentCheckField(Label = "Maximum length", Description = "Bold-only paragraphs of this many characters or fewer are flagged.")]
        [Range(1, 1000)]
        public int Max { get; set; } = 80;
    }
}
