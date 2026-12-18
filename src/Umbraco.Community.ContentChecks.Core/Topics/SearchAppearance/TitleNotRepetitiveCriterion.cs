using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a title that repeats the same word too often.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "title-not-repetitive",
    "Title not repetitive",
    Description = "The title doesn't repeat the same word over and over.",
    Group = "title",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed partial class TitleNotRepetitiveCriterion : SearchAppearanceCriterionBase<TitleNotRepetitiveCriterion.Settings>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, Settings config, ContentCheckCriterionContext context)
    {
        if (item.Title.Length == 0)
        {
            return Result(ContentCheckStatus.NotApplicable, "The page has no title.");
        }

        var repeated = Word().Matches(item.Title)
            .Select(m => m.Value.ToLowerInvariant())
            .GroupBy(w => w)
            .Where(g => g.Count() > config.MaxRepeats)
            .Select(g => $"\"{g.Key}\" ({g.Count()} times)")
            .ToList();

        return repeated.Count > 0
            ? Problem(
                $"The title repeats {string.Join(", ", repeated)}; more than {config.MaxRepeats} is too many.",
                "Say each word once or twice in the title",
                item.TitleElement)
            : Result(ContentCheckStatus.Pass, "The title doesn't repeat a word too often.");
    }

    [GeneratedRegex(@"[\p{L}\p{N}]+", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>
    /// The settings of <see cref="TitleNotRepetitiveCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets how many times a word may appear.
        /// </summary>
        [ContentCheckField(Label = "Most repeats", Description = "A word appearing more than this many times in the title is flagged.")]
        [Range(1, 100)]
        public int MaxRepeats { get; set; } = 2;
    }
}
