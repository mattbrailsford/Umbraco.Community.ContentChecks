using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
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
internal sealed class NotHiddenCriterion : SearchAppearanceCriterionBase<NotHiddenCriterion.Settings>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, Settings config, ContentCheckCriterionContext context)
    {
        var hidden = item.RobotsDirectives.Contains("noindex") || item.RobotsDirectives.Contains("none");
        if (!hidden)
        {
            return Result(ContentCheckStatus.Pass, "The page can be listed in search results.");
        }

        return config.ExpectNoindex
            ? Result(ContentCheckStatus.Pass, "The page is hidden from search results, as expected.")
            : Problem(
                "The page's robots meta tag says noindex, so search engines leave it out of their results.",
                "Remove noindex from the page so it can be listed in search results",
                item.RobotsElements.ToArray());
    }

    /// <summary>
    /// The settings of <see cref="NotHiddenCriterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets a value indicating whether the page is meant to be hidden from search.
        /// </summary>
        [ContentCheckField(Label = "Expect noindex", Description = "Accept a noindex robots tag, for pages meant to be hidden from search.")]
        public bool ExpectNoindex { get; set; }
    }
}
