using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a description that is too short to say much, or long enough to be cut off in search results.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "description-length",
    "Length",
    Description = "The description is long enough to say something and short enough to show in full.",
    Group = "description",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class DescriptionLengthCriterion : SearchAppearanceCriterionBase<DescriptionLengthCriterion.Settings>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, Settings config, ContentCheckCriterionContext context)
    {
        var length = item.Description.Length;
        if (length == 0)
        {
            return Result(ContentCheckStatus.NotApplicable, "The page has no meta description.");
        }

        if (length < config.Min)
        {
            return Problem(
                $"The description is {length} characters, under {config.Min}. It may say too little in search results.",
                $"Write at least {config.Min} characters so the description says enough in search results",
                item.DescriptionElement);
        }

        return length > config.Max
            ? Problem(
                $"The description is {length} characters, over {config.Max}. It may be cut off in search results.",
                $"Shorten the description to {config.Max} characters or fewer so it isn't cut off in search results",
                item.DescriptionElement)
            : Result(ContentCheckStatus.Pass, $"The description is {length} characters.");
    }

    /// <summary>
    /// The settings of <see cref="DescriptionLengthCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets the fewest characters a description should have.
        /// </summary>
        [ContentCheckField(Label = "Minimum length", Description = "Descriptions shorter than this many characters are flagged.")]
        [Range(1, 1000)]
        public int Min { get; set; } = 70;

        /// <summary>
        /// Gets or sets the most characters a description should have.
        /// </summary>
        [ContentCheckField(Label = "Maximum length", Description = "Descriptions longer than this many characters are flagged.")]
        [Range(1, 1000)]
        public int Max { get; set; } = 160;
    }
}
