using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a title that is only the site name, or a stock title such as "Home".
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "title-not-boilerplate",
    "Title not boilerplate",
    Description = "The title says what the page is about, not just the site name or \"Home\".",
    Group = "title",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class TitleNotBoilerplateCriterion : SearchAppearanceCriterionBase<object>
{
    private const string ListName = "boilerplateTitle";

    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, object config, ContentCheckCriterionContext context)
    {
        if (item.Title.Length == 0)
        {
            return Result(ContentCheckStatus.NotApplicable, "The page has no title.");
        }

        var boilerplate = context.PhraseLists.Get(ListName, context.Culture);
        var isSiteName = item.SiteNames.Any(n => string.Equals(n.Trim(), item.Title, StringComparison.OrdinalIgnoreCase));
        if (isSiteName || boilerplate.Contains(item.Title))
        {
            return Problem(
                isSiteName ? "The title is only the site name." : "The title is a stock title.",
                "Make the title say what this page is about",
                item.TitleElement);
        }

        return Result(ContentCheckStatus.Pass, "The title says more than the site name.");
    }
}
