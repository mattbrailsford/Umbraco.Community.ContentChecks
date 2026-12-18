using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds link text that is too long to take in at a glance.
/// </summary>
[ContentCheckCriterion(
    "links",
    "not-too-long",
    "Length",
    Description = "Link text is short enough to take in at a glance.",
    Group = "linkText",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class NotTooLongCriterion : LinkCriterionBase<NotTooLongCriterion.Settings>
{
    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, Settings config, ContentCheckCriterionContext context)
        => judged.Where(i => i.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > config.MaxWords).ToList();

    /// <inheritdoc />
    protected override string Describe(Settings config) => $"link text is longer than {config.MaxWords} words.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Shorten this link's text"
            : $"Shorten the text of these {count} links";

    /// <summary>
    /// The settings of <see cref="NotTooLongCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the most words link text should have.
        /// </summary>
        [ContentCheckField(Label = "Maximum words", Description = "Link text with more words than this is flagged.")]
        [Range(1, 100)]
        public int MaxWords { get; set; } = 15;
    }
}
