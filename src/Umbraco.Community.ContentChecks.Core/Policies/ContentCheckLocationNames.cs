using System.Text.Json;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Turns result locations into names an editor knows: tab, property and block labels, shared by the
/// check summary and the agent tool so they name a place the same way. One instance
/// serves one build; it holds that build's lookups, so each content type and each block value
/// is read once. Blocks are found by walking the document's own block values along the result's path,
/// so a block needs no policy of its own to be named.
/// </summary>
internal sealed class ContentCheckLocationNames
{
    private const int MaxLabelLength = 40;

    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ContentCheckElementSourceCollection _elementSources;
    private readonly IContent _content;
    private readonly IContentType? _rootType;
    private readonly Dictionary<Guid, IContentType?> _elementTypes = [];
    private readonly Dictionary<string, ContentCheckElementInstance?> _instances = [];
    private readonly Dictionary<Guid, Dictionary<Guid, string>> _labelTemplates = [];

    private ContentCheckLocationNames(
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources,
        IContent content,
        IContentType? rootType)
    {
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
        _content = content;
        _rootType = rootType;
    }

    /// <summary>
    /// Creates the names for one build, reading the document's content type once.
    /// </summary>
    /// <param name="contentTypeService">Looks up content types.</param>
    /// <param name="dataTypeService">Reads block configuration, for block label templates.</param>
    /// <param name="elementSources">Reads the blocks out of a block property's value.</param>
    /// <param name="content">The document being summarised.</param>
    /// <returns>The names for this build.</returns>
    public static async Task<ContentCheckLocationNames> CreateAsync(
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources,
        IContent content)
    {
        var rootType = await contentTypeService.GetAsync(content.ContentType.Key);
        return new ContentCheckLocationNames(contentTypeService, dataTypeService, elementSources, content, rootType);
    }

    /// <summary>
    /// Describes the place a target points at, with the names that say where it is.
    /// </summary>
    /// <param name="path">The blocks the result sits in, outermost first. Empty for the document itself.</param>
    /// <param name="target">The property the result is about. It must have a property alias unless <paramref name="path"/> is not empty (a block-level result), when only the blocks are described.</param>
    /// <returns>The place's tab and block steps, the names for its where, its page order, and the name of the innermost block's element type (null off a block or when unknown).</returns>
    public async Task<ContentCheckLocationDescription> DescribeAsync(
        IReadOnlyList<ContentCheckLocationStep> path, ContentCheckTarget target)
    {
        var where = new List<string>();
        var steps = new List<ContentCheckLocationDescriptionStep>();
        var ownerType = _rootType;
        ContentCheckElementInstance? parent = null;
        string? blockTypeName = null;
        var topLevelAlias = path.Count > 0 ? path[0].PropertyAlias : target.PropertyAlias!;

        var tab = TabOf(topLevelAlias);
        if (tab is not null)
        {
            where.Add(tab.Value.Name);
        }

        // Where the place sits on the page, compared step by step: tab, group in the tab, then each
        // block property's order and the block's index, ending at the target's own property order.
        // A property on no tab sorts after the tabs.
        var order = new List<int> { tab?.TabSortOrder ?? int.MaxValue, tab?.GroupSortOrder ?? int.MaxValue };

        for (var i = 0; i < path.Count; i++)
        {
            var step = path[i];
            var blockProperty = FindPropertyType(ownerType, step.PropertyAlias);
            var instance = FindInstance(path.Take(i + 1), parent, step, target);
            var elementType = instance is null ? null : await ElementTypeAsync(instance.ContentTypeKey);
            var label = FallbackLabel(instance, elementType, target.Culture);
            order.Add(blockProperty?.SortOrder ?? int.MaxValue);
            order.Add(step.Index);

            var blockPropertyName = PropertyName(blockProperty, step.PropertyAlias);
            where.Add(blockPropertyName);
            where.Add(label);
            steps.Add(new ContentCheckLocationDescriptionStep
            {
                PropertyAlias = step.PropertyAlias,
                PropertyName = blockPropertyName,
                ElementKey = step.ElementKey,
                LabelTemplate = instance is null ? null : await LabelTemplateOfAsync(blockProperty, instance.ContentTypeKey),
                FallbackLabel = label,
            });
            ownerType = elementType;
            parent = instance;
            blockTypeName = string.IsNullOrWhiteSpace(elementType?.Name) ? null : elementType.Name;
        }

        var targetProperty = target.PropertyAlias is null ? null : FindPropertyType(ownerType, target.PropertyAlias);

        // A block's label already says which block; the property inside it is the place's own alias.
        if (path.Count == 0)
        {
            where.Add(PropertyName(targetProperty, target.PropertyAlias!));
        }

        order.Add(targetProperty?.SortOrder ?? int.MaxValue);

        return new ContentCheckLocationDescription(
            tab?.Alias,
            steps,
            where,
            order,
            blockTypeName,
            targetProperty?.PropertyEditorAlias,
            targetProperty?.VariesByCulture() ?? true,
            targetProperty?.VariesBySegment() ?? true,
            tab?.Name,
            targetProperty is null ? null : PropertyName(targetProperty, target.PropertyAlias!));
    }

    private async Task<IContentType?> ElementTypeAsync(Guid key)
    {
        if (!_elementTypes.TryGetValue(key, out var type))
        {
            type = await _contentTypeService.GetAsync(key);
            _elementTypes[key] = type;
        }

        return type;
    }

    /// <summary>
    /// The block the step points at, read from the document's own value (or from the enclosing block's).
    /// Null when the block or its property is no longer there.
    /// </summary>
    private ContentCheckElementInstance? FindInstance(
        IEnumerable<ContentCheckLocationStep> prefix,
        ContentCheckElementInstance? parent,
        ContentCheckLocationStep step,
        ContentCheckTarget target)
    {
        var cacheKey = $"{ContentCheckLocations.PathKey(prefix)}|{target.Culture}|{target.Segment}";
        if (_instances.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        string? editorAlias;
        object? raw;
        if (parent is null)
        {
            var property = _content.Properties.FirstOrDefault(p => string.Equals(p.Alias, step.PropertyAlias, StringComparison.OrdinalIgnoreCase));
            editorAlias = property?.PropertyType.PropertyEditorAlias;
            raw = property is null
                ? null
                : _content.GetValue<string>(
                    property.Alias,
                    property.PropertyType.VariesByCulture() ? target.Culture : null,
                    property.PropertyType.VariesBySegment() ? target.Segment : null);
        }
        else
        {
            var value = ValueOf(parent, step.PropertyAlias, target.Culture);
            editorAlias = value?.PropertyEditorAlias;
            raw = value?.Value;
        }

        var instance = editorAlias is null
            ? null
            : _elementSources.FindByPropertyEditorAlias(editorAlias)?
                .GetElementInstances(raw)
                .FirstOrDefault(i => i.Key == step.ElementKey);

        _instances[cacheKey] = instance;
        return instance;
    }

    private static ContentCheckElementPropertyValue? ValueOf(ContentCheckElementInstance instance, string alias, string? culture)
        => instance.Values
            .Where(v => string.Equals(v.Alias, alias, StringComparison.OrdinalIgnoreCase))
            .OrderBy(v => v.Culture == culture ? 0 : v.Culture is null ? 1 : 2)
            .FirstOrDefault();

    private static IPropertyType? FindPropertyType(IContentType? type, string alias)
        => type?.CompositionPropertyTypes.FirstOrDefault(p => string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase));

    private static string PropertyName(IPropertyType? propertyType, string alias)
        => string.IsNullOrWhiteSpace(propertyType?.Name) ? alias : propertyType.Name;

    /// <summary>
    /// The label template the block property's configuration gives the block's element type, if any.
    /// The typed block configuration classes carry no label, so it is read from the raw configuration
    /// data, once per data type per build.
    /// </summary>
    private async Task<string?> LabelTemplateOfAsync(IPropertyType? blockProperty, Guid elementTypeKey)
    {
        if (blockProperty is null
            || blockProperty.PropertyEditorAlias is not (Cms.Core.Constants.PropertyEditors.Aliases.BlockList or Cms.Core.Constants.PropertyEditors.Aliases.BlockGrid))
        {
            return null;
        }

        if (!_labelTemplates.TryGetValue(blockProperty.DataTypeKey, out var labels))
        {
            var dataType = await _dataTypeService.GetAsync(blockProperty.DataTypeKey);
            labels = ReadLabels(dataType?.ConfigurationData);
            _labelTemplates[blockProperty.DataTypeKey] = labels;
        }

        return labels.GetValueOrDefault(elementTypeKey);
    }

    /// <summary>
    /// Reads each block's label template, by element type key, from a Block List or Block Grid configuration.
    /// Goes through JSON so it doesn't depend on which shape the configuration data was loaded in.
    /// </summary>
    private static Dictionary<Guid, string> ReadLabels(IDictionary<string, object>? configurationData)
    {
        var labels = new Dictionary<Guid, string>();
        if (configurationData is null || !configurationData.TryGetValue("blocks", out var blocks) || blocks is null)
        {
            return labels;
        }

        var json = JsonSerializer.SerializeToElement(blocks);
        if (json.ValueKind != JsonValueKind.Array)
        {
            return labels;
        }

        foreach (var block in json.EnumerateArray().Where(b => b.ValueKind == JsonValueKind.Object))
        {
            var key = block.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, "contentElementTypeKey", StringComparison.OrdinalIgnoreCase));
            var label = block.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, "label", StringComparison.OrdinalIgnoreCase));
            if (key.Value.ValueKind == JsonValueKind.String
                && Guid.TryParse(key.Value.GetString(), out var elementTypeKey)
                && label.Value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(label.Value.GetString()))
            {
                labels[elementTypeKey] = label.Value.GetString()!;
            }
        }

        return labels;
    }

    /// <summary>
    /// The tab holding a top-level property. Null when the property is on no tab, so a group that
    /// is not inside a tab names none.
    /// </summary>
    private (string Alias, string Name, int TabSortOrder, int GroupSortOrder)? TabOf(string propertyAlias)
    {
        var groups = _rootType?.CompositionPropertyGroups.ToList();
        var group = groups?.FirstOrDefault(g => g.PropertyTypes?.Any(p => string.Equals(p.Alias, propertyAlias, StringComparison.OrdinalIgnoreCase)) == true);
        if (group is null)
        {
            return null;
        }

        // A group inside a tab has an alias like "tab/group"; the tab is the first segment.
        var tab = group.Type == PropertyGroupType.Tab
            ? group
            : groups!.FirstOrDefault(g => g.Type == PropertyGroupType.Tab && g.Alias == group.Alias.Split('/')[0]);

        // A property directly on a tab has no group inside it, so it sorts first (0) in its tab; a
        // group's own sort order is only compared with other groups'.
        var groupSortOrder = group == tab ? 0 : group.SortOrder;
        return tab is null ? null : (tab.Alias, string.IsNullOrWhiteSpace(tab.Name) ? tab.Alias : tab.Name, tab.SortOrder, groupSortOrder);
    }

    /// <summary>
    /// The block's first non-empty short text value (by tab, then property order) cut to 40 characters,
    /// else the element type's name ("Image block"). Never an index or the alias of a type with a name.
    /// </summary>
    private static string FallbackLabel(ContentCheckElementInstance? instance, IContentType? elementType, string? culture)
    {
        if (instance is not null && elementType is not null)
        {
            var groups = elementType.CompositionPropertyGroups.ToList();
            foreach (var property in elementType.CompositionPropertyTypes
                .Where(p => p.PropertyEditorAlias == Cms.Core.Constants.PropertyEditors.Aliases.TextBox)
                .OrderBy(p => groups.FirstOrDefault(g => g.PropertyTypes?.Any(t => t.Alias == p.Alias) == true)?.SortOrder ?? int.MaxValue)
                .ThenBy(p => p.SortOrder))
            {
                if (ValueOf(instance, property.Alias, culture)?.Value is string value && !string.IsNullOrWhiteSpace(value))
                {
                    var text = value.Trim();
                    return text.Length > MaxLabelLength ? text[..MaxLabelLength] + "…" : text;
                }
            }
        }

        return string.IsNullOrWhiteSpace(elementType?.Name) ? instance?.ContentTypeAlias ?? "Block" : elementType.Name;
    }
}

/// <summary>
/// Where a target sits, in names an editor knows.
/// </summary>
/// <param name="TabAlias">The alias of the top-level property's tab, or <c>null</c> when it is on no tab.</param>
/// <param name="Steps">The blocks down to the property, outermost first. Empty for the document itself.</param>
/// <param name="Where">The tab, property and block names from the page down. For display only.</param>
/// <param name="Order">Where the place sits on the page, to compare step by step.</param>
/// <param name="BlockTypeName">The innermost block's element type name, or <c>null</c> off a block or when unknown.</param>
/// <param name="EditorAlias">The target property's editor alias, or <c>null</c> when the target names no property or it is unknown.</param>
/// <param name="VariesByCulture">Whether the target property varies by culture (<c>true</c> when unknown).</param>
/// <param name="VariesBySegment">Whether the target property varies by segment (<c>true</c> when unknown).</param>
/// <param name="TabName">The name of the top-level property's tab, or <c>null</c> when it is on no tab.</param>
/// <param name="FieldName">The target property's name as the editor sees it, or <c>null</c> when the target names no property or it is unknown.</param>
internal sealed record ContentCheckLocationDescription(
    string? TabAlias,
    IReadOnlyList<ContentCheckLocationDescriptionStep> Steps,
    IReadOnlyList<string> Where,
    IReadOnlyList<int> Order,
    string? BlockTypeName,
    string? EditorAlias = null,
    bool VariesByCulture = true,
    bool VariesBySegment = true,
    string? TabName = null,
    string? FieldName = null);

/// <summary>
/// One block on the way to a described place.
/// </summary>
internal sealed class ContentCheckLocationDescriptionStep
{
    /// <summary>
    /// Gets the alias of the block property.
    /// </summary>
    public required string PropertyAlias { get; init; }

    /// <summary>
    /// Gets the block's key.
    /// </summary>
    public required Guid ElementKey { get; init; }

    /// <summary>
    /// Gets the block property's name as the editor sees it (its alias when the property type is unknown).
    /// </summary>
    public required string PropertyName { get; init; }

    /// <summary>
    /// Gets the block's label template from its configuration, if any.
    /// </summary>
    public string? LabelTemplate { get; init; }

    /// <summary>
    /// Gets the label to show when the template can't be filled.
    /// </summary>
    public required string FallbackLabel { get; init; }
}
