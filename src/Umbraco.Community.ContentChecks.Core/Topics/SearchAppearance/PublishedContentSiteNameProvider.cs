using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Takes the site's name from the name of the page's root ancestor (the home page); a root page
/// is its own site.
/// </summary>
internal sealed class PublishedContentSiteNameProvider : IContentCheckSiteNameProvider
{
    private readonly IDocumentNavigationQueryService _navigation;
    private readonly IPublishedContentCache _contentCache;

    /// <summary>
    /// Initializes a new instance of the <see cref="PublishedContentSiteNameProvider"/> class.
    /// </summary>
    /// <param name="navigation">Finds the page's ancestors.</param>
    /// <param name="contentCache">Reads the root page's name.</param>
    public PublishedContentSiteNameProvider(IDocumentNavigationQueryService navigation, IPublishedContentCache contentCache)
    {
        _navigation = navigation;
        _contentCache = contentCache;
    }

    /// <inheritdoc />
    public async Task<string?> GetSiteNameAsync(Guid contentKey, string? culture)
    {
        // Ancestors come nearest first, so the root is the last.
        var rootKey = _navigation.TryGetAncestorsKeys(contentKey, out var ancestors) && ancestors.Any()
            ? ancestors.Last()
            : contentKey;

        var root = await _contentCache.GetByIdAsync(rootKey, preview: true).ConfigureAwait(false);
        if (root is null)
        {
            return null;
        }

        return culture is not null && root.Cultures.TryGetValue(culture, out var variant)
            ? variant.Name
            : root.Name;
    }
}
