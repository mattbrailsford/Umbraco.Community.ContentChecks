using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Fields;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Default <see cref="IContentCheckAttributionBuilder"/>: reads the item's fields (and those of
/// its blocks), resolves their media and content keys to URLs, and matches the page against them.
/// </summary>
internal sealed class ContentCheckAttributionBuilder : IContentCheckAttributionBuilder
{
    private readonly ContentCheckFieldReader _fieldReader;
    private readonly IPublishedUrlProvider _urlProvider;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IDomainService _domainService;
    private readonly IDocumentNavigationQueryService _navigationQueryService;
    private readonly ILogger<ContentCheckAttributionBuilder> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckAttributionBuilder"/> class.
    /// </summary>
    /// <param name="fieldReader">Reads the item's field values.</param>
    /// <param name="urlProvider">Resolves media and content keys to URLs.</param>
    /// <param name="umbracoContextFactory">Supplies the Umbraco context URL resolution needs outside a web request.</param>
    /// <param name="domainService">Reads the domains assigned to the page and its ancestors.</param>
    /// <param name="navigationQueryService">Finds the page's ancestors.</param>
    /// <param name="logger">The logger.</param>
    public ContentCheckAttributionBuilder(
        ContentCheckFieldReader fieldReader,
        IPublishedUrlProvider urlProvider,
        IUmbracoContextFactory umbracoContextFactory,
        IDomainService domainService,
        IDocumentNavigationQueryService navigationQueryService,
        ILogger<ContentCheckAttributionBuilder> logger)
    {
        _fieldReader = fieldReader;
        _urlProvider = urlProvider;
        _umbracoContextFactory = umbracoContextFactory;
        _domainService = domainService;
        _navigationQueryService = navigationQueryService;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ContentCheckPageAttribution> BuildAsync(
        IContentCheckSnapshot content,
        string? culture,
        string? segment,
        ContentCheckPageModel model,
        string? pageUrl,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (model.ContentArea is null)
        {
            _logger.LogInformation(
                "No content area (<main> or [role=\"main\"]) was found on the page for content {ContentKey}, culture {Culture}; only elements that match a field are treated as editor content.",
                content.Key,
                culture ?? "(invariant)");
        }

        var values = await _fieldReader.ReadAsync(content, culture, segment, includeNestedBlocks: true);

        // Built once per run: the domains on the page or the nearest ancestor that has them, plus the fetched page's host.
        var ownHosts = ContentCheckOwnHostNormalizer.Create(await GetAssignedDomainNamesAsync(content.Key), pageUrl);

        // Runs happen outside a web request (a hosted service), where URL resolution has no context.
        ContentCheckAttributionIndex index;
        using (_umbracoContextFactory.EnsureUmbracoContext())
        {
            index = ContentCheckAttributionIndex.Build(
                values,
                content.GetName(culture),
                key => NullIfEmpty(_urlProvider.GetMediaUrl(key, UrlMode.Relative, culture)),
                key => NullIfEmpty(_urlProvider.GetUrl(key, UrlMode.Relative, culture)),
                ownHosts);
        }

        return ContentCheckPageAttribution.Build(model, index, culture, segment, ownHosts);
    }

    // The page's root is whatever carries the domains: the page itself, else its nearest ancestor with any.
    private async Task<IReadOnlyList<string>> GetAssignedDomainNamesAsync(Guid contentKey)
    {
        var keys = new List<Guid> { contentKey };
        if (_navigationQueryService.TryGetAncestorsKeys(contentKey, out var ancestors))
        {
            keys.AddRange(ancestors);
        }

        foreach (var key in keys)
        {
            var domains = (await _domainService.GetAssignedDomainsAsync(key, includeWildcards: false)).ToList();
            if (domains.Count > 0)
            {
                return domains.Select(d => d.DomainName).ToList();
            }
        }

        return [];
    }

    // The provider answers "#" for content it can't route.
    private static string? NullIfEmpty(string? url)
        => string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
}
