using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a page that tells search engines to leave it out of their results.
/// </summary>
[ContentCheckCriterion(
    "search-appearance",
    "not-hidden",
    "Not hidden from search",
    Description = "The page isn't marked noindex, so search engines can list it.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class NotHiddenCriterion : SearchAppearanceCriterionBase<object>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, object config, ContentCheckCriterionContext context)
    {
        var hidden = item.RobotsDirectives.Contains("noindex") || item.RobotsDirectives.Contains("none");
        if (!hidden)
        {
            return Result(ContentCheckStatus.Pass, "The page can be listed in search results.");
        }

        return Problem(
            "The page's robots meta tag says noindex, so search engines leave it out of their results.",
            "Remove noindex from the page so it can be listed in search results",
            item.RobotsElements.ToArray());
    }
}
