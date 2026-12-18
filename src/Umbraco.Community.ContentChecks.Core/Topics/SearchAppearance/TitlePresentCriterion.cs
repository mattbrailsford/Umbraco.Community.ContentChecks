using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a page with no title, or an empty one.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "title-present",
    "Title present",
    Description = "The page has a title.",
    Group = "title",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class TitlePresentCriterion : SearchAppearanceCriterionBase<object>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, object config, ContentCheckCriterionContext context)
        => item.Title.Length == 0
            ? Problem("The page has no title (or an empty one).", "Give the page a title", item.TitleElement)
            : Result(ContentCheckStatus.Pass, "The page has a title.");
}
