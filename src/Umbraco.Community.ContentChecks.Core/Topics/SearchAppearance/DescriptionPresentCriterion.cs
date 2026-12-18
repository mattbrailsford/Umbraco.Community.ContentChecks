using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a page with no meta description, or an empty one.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "description-present",
    "Description present",
    Description = "The page has a meta description.",
    Group = "description",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class DescriptionPresentCriterion : SearchAppearanceCriterionBase<object>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, object config, ContentCheckCriterionContext context)
        => item.Description.Length == 0
            ? Problem("The page has no meta description (or an empty one).", "Write a short description of the page", item.DescriptionElement)
            : Result(ContentCheckStatus.Pass, "The page has a meta description.");
}
