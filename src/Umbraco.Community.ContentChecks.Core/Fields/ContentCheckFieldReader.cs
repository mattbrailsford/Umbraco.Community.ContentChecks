using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// Lists the property values a property topic reads: the item's own, and, when asked, those of every
/// block nested inside it at any depth, each with the path of blocks it was found through. One value
/// per property, narrowed to the run's culture and segment by that property's own variance.
/// </summary>
internal sealed class ContentCheckFieldReader
{
    private readonly ContentCheckElementSourceCollection _elementSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckFieldReader"/> class.
    /// </summary>
    /// <param name="elementSources">Finds the blocks inside a property's value, per property editor.</param>
    public ContentCheckFieldReader(ContentCheckElementSourceCollection elementSources)
        => _elementSources = elementSources;

    /// <summary>
    /// Reads the values a check run sees: the page reads its own properties and every nested block;
    /// a cascaded element (the run's content is an element-instance snapshot) reads its own properties
    /// only, since each of its nested blocks is checked as an element of its own.
    /// </summary>
    /// <param name="context">The run's context.</param>
    /// <param name="defaultCulture">The default language's ISO code for nested culture-variant values, or <c>null</c>.</param>
    /// <param name="elementTypeLookup">Finds a nested block's element type by key, or <c>null</c>.</param>
    /// <returns>The values the run reads.</returns>
    public IReadOnlyList<ContentCheckFieldValue> Read(
        ContentCheckContext context,
        string? defaultCulture,
        Func<Guid, IContentTypeComposition?> elementTypeLookup)
        => Read(
            context.Content,
            context.Culture,
            context.Segment,
            includeNestedBlocks: context.Content is not ContentCheckElementInstanceSnapshot,
            defaultCulture,
            elementTypeLookup);

    /// <summary>
    /// Reads the values of one item, narrowed to the run's culture and segment.
    /// </summary>
    /// <param name="snapshot">The item to read.</param>
    /// <param name="culture">The run's culture, or <c>null</c>.</param>
    /// <param name="segment">The run's segment, or <c>null</c>.</param>
    /// <param name="includeNestedBlocks">Whether to also read every block nested in the item. True on
    /// the page itself; false on a cascaded element, which reads its own properties only.</param>
    /// <param name="defaultCulture">The default language's ISO code, read for a culture-variant nested
    /// value when no culture is requested; or <c>null</c> when unknown.</param>
    /// <param name="elementTypeLookup">Returns a nested block's element type by key (for its property
    /// variance), or <c>null</c> when it can't be loaded. Callers pass one that caches.</param>
    /// <returns>The values: one per property, as each property's variance narrows it.</returns>
    public IReadOnlyList<ContentCheckFieldValue> Read(
        IContentCheckSnapshot snapshot,
        string? culture,
        string? segment,
        bool includeNestedBlocks,
        string? defaultCulture,
        Func<Guid, IContentTypeComposition?> elementTypeLookup)
    {
        var results = new List<ContentCheckFieldValue>();
        Collect(snapshot, culture, segment, includeNestedBlocks, defaultCulture, elementTypeLookup, [], results);
        return results;
    }

    private void Collect(
        IContentCheckSnapshot snapshot,
        string? culture,
        string? segment,
        bool includeNestedBlocks,
        string? defaultCulture,
        Func<Guid, IContentTypeComposition?> elementTypeLookup,
        IReadOnlyList<ContentCheckLocationStep> path,
        List<ContentCheckFieldValue> results)
    {
        foreach (var property in snapshot.GetPropertyValues(culture, segment))
        {
            results.Add(new ContentCheckFieldValue
            {
                Alias = property.Alias,
                PropertyEditorAlias = property.PropertyEditorAlias,
                Value = property.Value,
                Path = path,
            });

            var source = includeNestedBlocks && property.PropertyEditorAlias is not null
                ? _elementSources.FindByPropertyEditorAlias(property.PropertyEditorAlias)
                : null;
            if (source is null)
            {
                continue;
            }

            var index = 0;
            foreach (var instance in source.GetElementInstances(property.Value))
            {
                index++;
                var stepPath = new List<ContentCheckLocationStep>(path)
                {
                    new() { PropertyAlias = property.Alias, ElementKey = instance.Key, Index = index },
                };
                var nested = new ContentCheckElementInstanceSnapshot(
                    instance, snapshot.VersionId, elementTypeLookup(instance.ContentTypeKey), defaultCulture);
                Collect(nested, culture, segment, includeNestedBlocks, defaultCulture, elementTypeLookup, stepPath, results);
            }
        }
    }
}
