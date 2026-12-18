using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a title that is long enough to be cut off in search results.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "title-length",
    "Length",
    Description = "The title is short enough to show in full in search results.",
    Group = "title",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class TitleLengthCriterion : SearchAppearanceCriterionBase<TitleLengthCriterion.Settings>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, Settings config, ContentCheckCriterionContext context)
    {
        if (item.Title.Length == 0)
        {
            return Result(ContentCheckStatus.NotApplicable, "The page has no title.");
        }

        return item.Title.Length > config.Max
            ? Problem(
                $"The title is {item.Title.Length} characters, over {config.Max}. It may be cut off in search results.",
                $"Shorten the title to {config.Max} characters or fewer so it isn't cut off in search results",
                item.TitleElement)
            : Result(ContentCheckStatus.Pass, $"The title is {item.Title.Length} characters.");
    }

    /// <summary>
    /// The settings of <see cref="TitleLengthCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the most characters a title should have.
        /// </summary>
        [ContentCheckField(Label = "Maximum length", Description = "Titles longer than this many characters are flagged.")]
        [Range(1, 1000)]
        public int Max { get; set; } = 60;
    }
}
