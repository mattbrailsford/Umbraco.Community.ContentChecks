using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Judges the pages and media the content's pickers and links point at: that each still exists,
/// is not in the recycle bin, and (for a page) is published.
/// </summary>
/// <remarks>
/// Reads the Content Picker, Multinode Treepicker, Multi URL Picker, Media Picker and Rich Text
/// properties, in blocks at any depth; other editors and external links are not checked.
/// </remarks>
[ContentCheck("link-targets", "Link targets", Cost = ContentCheckCost.Free, Kind = ContentCheckKind.Deterministic)]
internal sealed class LinkTargetsCheck : PropertyTopicContentCheckBase<LinkTargetItem, LinkTargetsCheckConfig>
{
    private readonly ContentCheckFieldReader _fieldReader;
    private readonly IContentTypeService _contentTypeService;
    private readonly ILanguageService _languageService;
    private readonly IContentService _contentService;
    private readonly IMediaService _mediaService;

    /// <summary>
    /// Initializes a new instance of the <see cref="LinkTargetsCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="fieldReader">Reads the item's field values, and those of its blocks.</param>
    /// <param name="contentTypeService">Loads the element types of nested blocks.</param>
    /// <param name="languageService">Finds the default language.</param>
    /// <param name="contentService">Looks up the pages that are linked to.</param>
    /// <param name="mediaService">Looks up the media that is linked to.</param>
    /// <param name="logger">The logger.</param>
    public LinkTargetsCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ContentCheckFieldReader fieldReader,
        IContentTypeService contentTypeService,
        ILanguageService languageService,
        IContentService contentService,
        IMediaService mediaService,
        ILogger<LinkTargetsCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
        _fieldReader = fieldReader;
        _contentTypeService = contentTypeService;
        _languageService = languageService;
        _contentService = contentService;
        _mediaService = mediaService;
    }

    /// <inheritdoc />
    public override string Description => "Checks that the pages and media the content links to still exist and are published.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<LinkTargetItem>> CollectItemsAsync(
        ContentCheckContext context,
        LinkTargetsCheckConfig config,
        CancellationToken cancellationToken)
    {
        var defaultCulture = context.Culture is null ? await _languageService.GetDefaultIsoCodeAsync() : null;

        // Scoped to this run: a page with many blocks of one type loads that type once.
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

        var found = new List<(ContentCheckFieldValue Field, ContentCheckLinkReference Link)>();
        foreach (var field in _fieldReader.Read(context.Content, context.Culture, context.Segment, includeNestedBlocks: true, defaultCulture, LookUp))
        {
            foreach (var link in ContentCheckLinkValueParser.Parse(field.PropertyEditorAlias, field.Value))
            {
                if (link.Key is not null && link.Kind != ContentCheckLinkKind.External)
                {
                    found.Add((field, link));
                }
            }
        }

        if (found.Count == 0)
        {
            return [];
        }

        // One lookup per service, whatever the number of links.
        var documents = Lookup(found, ContentCheckLinkKind.Document, keys => _contentService.GetByIds(keys), d => d.Key);
        var media = Lookup(found, ContentCheckLinkKind.Media, keys => _mediaService.GetByIds(keys), m => m.Key);
        var schedules = ScheduledToPublish(documents.Values.Where(d => d.Trashed is false && !IsPublished(d, context.Culture)), context.Culture);

        var items = new List<LinkTargetItem>();
        var seen = new HashSet<(string, string, ContentCheckLinkKind, Guid)>();
        foreach (var (field, link) in found)
        {
            var pathKey = string.Join('/', field.Path.Select(p => $"{p.PropertyAlias}:{p.ElementKey}"));
            if (!seen.Add((field.Alias, pathKey, link.Kind, link.Key!.Value)))
            {
                continue;
            }

            var state = link.Kind == ContentCheckLinkKind.Document
                ? DocumentState(documents.GetValueOrDefault(link.Key.Value), schedules, context.Culture)
                : MediaState(media.GetValueOrDefault(link.Key.Value));
            items.Add(new LinkTargetItem(field, link, state, context.Culture, context.Segment));
        }

        return items;
    }

    private static Dictionary<Guid, T> Lookup<T>(
        List<(ContentCheckFieldValue Field, ContentCheckLinkReference Link)> found,
        ContentCheckLinkKind kind,
        Func<Guid[], IEnumerable<T>> load,
        Func<T, Guid> keyOf)
    {
        var keys = found.Where(f => f.Link.Kind == kind).Select(f => f.Link.Key!.Value).Distinct().ToArray();
        return keys.Length == 0 ? [] : load(keys).ToDictionary(keyOf);
    }

    private static LinkTargetState MediaState(IMedia? media)
        => media is null ? LinkTargetState.Missing : media.Trashed ? LinkTargetState.Trashed : LinkTargetState.Fine;

    private static LinkTargetState DocumentState(IContent? document, HashSet<Guid> scheduled, string? culture)
    {
        if (document is null)
        {
            return LinkTargetState.Missing;
        }

        if (document.Trashed)
        {
            return LinkTargetState.Trashed;
        }

        return IsPublished(document, culture) || scheduled.Contains(document.Key)
            ? LinkTargetState.Fine
            : LinkTargetState.Unpublished;
    }

    // A page that varies by culture is published per culture; otherwise it is published or not.
    private static bool IsPublished(IContent document, string? culture)
        => culture is not null && document.ContentType.Variations.HasFlag(ContentVariation.Culture)
            ? document.IsCulturePublished(culture)
            : document.Published;

    // Pages with a release date set for the run's culture (or for the invariant page) count as published.
    private HashSet<Guid> ScheduledToPublish(IEnumerable<IContent> unpublished, string? culture)
    {
        var keys = unpublished.Select(d => d.Key).ToArray();
        if (keys.Length == 0)
        {
            return [];
        }

        return _contentService.GetContentSchedulesByKeys(keys)
            .Where(entry => entry.Value.Any(s =>
                s.Action == ContentScheduleAction.Release
                && (s.Culture == Cms.Core.Constants.System.InvariantCulture
                    || string.Equals(s.Culture, culture, StringComparison.OrdinalIgnoreCase))))
            .Select(entry => entry.Key)
            .ToHashSet();
    }
}
