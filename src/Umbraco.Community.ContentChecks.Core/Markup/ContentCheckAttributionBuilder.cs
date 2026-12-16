using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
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
    private readonly IContentTypeService _contentTypeService;
    private readonly ILanguageService _languageService;
    private readonly IPublishedUrlProvider _urlProvider;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly ILogger<ContentCheckAttributionBuilder> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckAttributionBuilder"/> class.
    /// </summary>
    /// <param name="fieldReader">Reads the item's field values.</param>
    /// <param name="contentTypeService">Loads the element types of nested blocks.</param>
    /// <param name="languageService">Finds the default language.</param>
    /// <param name="urlProvider">Resolves media and content keys to URLs.</param>
    /// <param name="umbracoContextFactory">Supplies the Umbraco context URL resolution needs outside a web request.</param>
    /// <param name="logger">The logger.</param>
    public ContentCheckAttributionBuilder(
        ContentCheckFieldReader fieldReader,
        IContentTypeService contentTypeService,
        ILanguageService languageService,
        IPublishedUrlProvider urlProvider,
        IUmbracoContextFactory umbracoContextFactory,
        ILogger<ContentCheckAttributionBuilder> logger)
    {
        _fieldReader = fieldReader;
        _contentTypeService = contentTypeService;
        _languageService = languageService;
        _urlProvider = urlProvider;
        _umbracoContextFactory = umbracoContextFactory;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<ContentCheckPageAttribution> BuildAsync(
        IContentCheckSnapshot content,
        string? culture,
        string? segment,
        ContentCheckPageModel model,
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

        var defaultCulture = await _languageService.GetDefaultIsoCodeAsync();

        // Scoped to this call: a page with many blocks of one type loads that type once.
        var elementTypes = new Dictionary<Guid, IContentTypeComposition?>();
        IContentTypeComposition? LookUp(Guid key)
        {
            if (!elementTypes.TryGetValue(key, out var type))
            {
                type = _contentTypeService.Get(key);
                elementTypes[key] = type;
            }

            return type;
        }

        var values = _fieldReader.Read(content, culture, segment, includeNestedBlocks: true, defaultCulture, LookUp);

        // Runs happen outside a web request (a hosted service), where URL resolution has no context.
        ContentCheckAttributionIndex index;
        using (_umbracoContextFactory.EnsureUmbracoContext())
        {
            index = ContentCheckAttributionIndex.Build(
                values,
                content.GetName(culture),
                key => NullIfEmpty(_urlProvider.GetMediaUrl(key, UrlMode.Relative, culture)),
                key => NullIfEmpty(_urlProvider.GetUrl(key, UrlMode.Relative, culture)));
        }

        return ContentCheckPageAttribution.Build(model, index, culture, segment);
    }

    // The provider answers "#" for content it can't route.
    private static string? NullIfEmpty(string? url)
        => string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
}
