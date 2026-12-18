using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Judges how the page will look in search results: its title, description, robots tag and canonical link.
/// </summary>
/// <remarks>
/// Reads the page's <c>&lt;head&gt;</c> only and doesn't match what it finds to fields: every finding
/// takes its criterion's fixer, so the editor sees it. The findings point at head elements, which
/// page attribution doesn't know, so it keeps them as they are.
/// </remarks>
[ContentCheck("search-appearance", "Search appearance", Cost = ContentCheckCost.Metered, Kind = ContentCheckKind.Deterministic, Icon = "icon-search")]
internal sealed class SearchAppearanceCheck : MarkupTopicContentCheckBase<PageHeadItem, SearchAppearanceCheckConfig>
{
    private readonly IContentCheckSiteNameProvider _siteNames;

    /// <summary>
    /// Initializes a new instance of the <see cref="SearchAppearanceCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="siteNames">Tells what the site is called.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    public SearchAppearanceCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        IContentCheckSiteNameProvider siteNames,
        ILogger<SearchAppearanceCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
        _siteNames = siteNames;
    }

    /// <inheritdoc />
    public override string Description => "Checks the page's title, description and search settings, so it shows up well in search results.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<PageHeadItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        SearchAppearanceCheckConfig config,
        CancellationToken cancellationToken)
    {
        var document = await context.GetDocumentAsync().ConfigureAwait(false);
        var head = document.DocumentNode.Descendants("head").FirstOrDefault();

        var names = new List<string>();
        if (await _siteNames.GetSiteNameAsync(context.Content.Key, context.Culture).ConfigureAwait(false) is { Length: > 0 } siteName)
        {
            names.Add(siteName);
        }

        // A page that names its own site says so best.
        var declared = head?.Descendants("meta")
            .FirstOrDefault(m => string.Equals(m.GetAttributeValue("property", string.Empty), "og:site_name", StringComparison.OrdinalIgnoreCase))
            ?.GetAttributeValue("content", string.Empty);
        if (!string.IsNullOrWhiteSpace(declared))
        {
            names.Add(HtmlAgilityPack.HtmlEntity.DeEntitize(declared));
        }

        return [new PageHeadItem(head, context.Markup.Url, names)];
    }
}
