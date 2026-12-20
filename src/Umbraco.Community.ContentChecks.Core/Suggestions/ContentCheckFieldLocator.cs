using System.Text.Json.Nodes;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Finds one field on a page by the path of blocks leading to it, reading the blocks with the
/// registered element sources, and reports what a suggestion needs to know about it: its value,
/// culture, segment, editor, data type and character limit.
/// </summary>
internal sealed class ContentCheckFieldLocator
{
    private static readonly HashSet<string> _supportedEditors = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.PropertyEditors.Aliases.TextBox,
        Constants.PropertyEditors.Aliases.TextArea,
        Constants.PropertyEditors.Aliases.RichText,
    };

    private static readonly HashSet<string> _limitedEditors = new(StringComparer.OrdinalIgnoreCase)
    {
        Constants.PropertyEditors.Aliases.TextBox,
        Constants.PropertyEditors.Aliases.TextArea,
    };

    private readonly ContentCheckElementSourceCollection _elementSources;
    private readonly IContentTypeService _contentTypeService;
    private readonly IPropertyEditorSchemaService _schemaService;
    private readonly ILanguageService _languageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckFieldLocator"/> class.
    /// </summary>
    /// <param name="elementSources">Finds the blocks inside a property's value, per property editor.</param>
    /// <param name="contentTypeService">Loads the element types of nested blocks.</param>
    /// <param name="schemaService">Reads a data type's character limit.</param>
    /// <param name="languageService">Finds the default language.</param>
    public ContentCheckFieldLocator(
        ContentCheckElementSourceCollection elementSources,
        IContentTypeService contentTypeService,
        IPropertyEditorSchemaService schemaService,
        ILanguageService languageService)
    {
        _elementSources = elementSources;
        _contentTypeService = contentTypeService;
        _schemaService = schemaService;
        _languageService = languageService;
    }

    /// <summary>
    /// Says whether a suggestion can be written for a field on this property editor.
    /// </summary>
    /// <param name="editorAlias">The property editor's alias.</param>
    /// <returns>True for a Textbox, Textarea or Rich Text editor.</returns>
    public static bool IsSupportedEditor(string? editorAlias)
        => editorAlias is not null && _supportedEditors.Contains(editorAlias);

    /// <summary>
    /// Finds a field.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="fieldAlias">The field's property alias, on the page itself or on the last block in the path.</param>
    /// <param name="path">The blocks leading to the field, outermost first. Empty when the field is on the page.
    /// The first step's property alias is the page property <paramref name="topLevelValue"/> is the value of.</param>
    /// <param name="topLevelValue">The value of the page's top-level property: the saved one, or one being tried.
    /// With an empty path, the value of the field itself.</param>
    /// <param name="culture">The culture asked for, or null. Narrowed by each property's own variance.</param>
    /// <param name="segment">The segment asked for, or null. Narrowed by each property's own variance.</param>
    /// <returns>The field, or not found, or unsupported.</returns>
    public async Task<ContentCheckFieldLookupResult> FindFieldAsync(
        IContent page,
        string fieldAlias,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment)
    {
        var topAlias = path.Count > 0 ? path[0].PropertyAlias : fieldAlias;
        var pageType = await _contentTypeService.GetAsync(page.ContentType.Key);
        var topProperty = pageType?.CompositionPropertyTypes
            .FirstOrDefault(p => string.Equals(p.Alias, topAlias, StringComparison.OrdinalIgnoreCase));
        if (topProperty is null)
        {
            return ContentCheckFieldLookupResult.NotFound;
        }

        var topCulture = topProperty.VariesByCulture() ? culture : null;
        var topSegment = topProperty.VariesBySegment() ? segment : null;
        if (path.Count == 0)
        {
            var siblings = page.Properties
                .Where(p => !string.Equals(p.Alias, fieldAlias, StringComparison.OrdinalIgnoreCase)
                    && _supportedEditors.Contains(p.PropertyType.PropertyEditorAlias))
                .Select(p => KeyValuePair.Create(
                    p.PropertyType.Name,
                    SiblingText(
                        p.PropertyType.PropertyEditorAlias,
                        page.GetValue<string>(
                            p.Alias,
                            p.PropertyType.VariesByCulture() ? culture : null,
                            p.PropertyType.VariesBySegment() ? segment : null))))
                .Where(p => !string.IsNullOrWhiteSpace(p.Value))
                .Select(p => KeyValuePair.Create(p.Key, p.Value!))
                .ToList();
            return await BuildAsync(topProperty, topProperty.PropertyEditorAlias, topLevelValue, topCulture, topSegment, siblings);
        }

        var defaultCulture = culture is null ? await _languageService.GetDefaultIsoCodeAsync() : null;
        object? containerValue = topLevelValue;
        string? containerEditor = topProperty.PropertyEditorAlias;
        ContentCheckElementInstance? current = null;
        for (var i = 0; i < path.Count; i++)
        {
            if (i > 0)
            {
                // Step i's property lives on the block found by step i - 1.
                var held = await ReadPropertyAsync(current!, path[i].PropertyAlias, culture, segment, defaultCulture);
                if (held is null)
                {
                    return ContentCheckFieldLookupResult.NotFound;
                }

                containerValue = held.Value;
                containerEditor = held.PropertyEditorAlias;
            }

            var source = containerEditor is null ? null : _elementSources.FindByPropertyEditorAlias(containerEditor);
            current = source?.GetElementInstances(containerValue).FirstOrDefault(e => e.Key == path[i].ElementKey);
            if (current is null)
            {
                return ContentCheckFieldLookupResult.NotFound;
            }
        }

        var element = current!;
        var elementType = await _contentTypeService.GetAsync(element.ContentTypeKey);
        var fieldType = elementType?.CompositionPropertyTypes
            .FirstOrDefault(p => string.Equals(p.Alias, fieldAlias, StringComparison.OrdinalIgnoreCase));
        var field = await ReadPropertyAsync(element, fieldAlias, culture, segment, defaultCulture, elementType);
        if (fieldType is null || field is null)
        {
            return ContentCheckFieldLookupResult.NotFound;
        }

        var blockSiblings = new List<KeyValuePair<string, string>>();
        foreach (var other in elementType!.CompositionPropertyTypes.Where(p =>
            !string.Equals(p.Alias, fieldAlias, StringComparison.OrdinalIgnoreCase) && _supportedEditors.Contains(p.PropertyEditorAlias)))
        {
            var otherValue = SiblingText(
                other.PropertyEditorAlias,
                ToStoredString((await ReadPropertyAsync(element, other.Alias, culture, segment, defaultCulture, elementType))?.Value));
            if (!string.IsNullOrWhiteSpace(otherValue))
            {
                blockSiblings.Add(KeyValuePair.Create(other.Name, otherValue));
            }
        }

        return await BuildAsync(fieldType, fieldType.PropertyEditorAlias, ToStoredString(field.Value), field.Culture, field.Segment, blockSiblings);
    }

    private async Task<ContentCheckElementPropertyValue?> ReadPropertyAsync(
        ContentCheckElementInstance instance,
        string alias,
        string? culture,
        string? segment,
        string? defaultCulture,
        IContentTypeComposition? elementType = null)
    {
        elementType ??= await _contentTypeService.GetAsync(instance.ContentTypeKey);
        var propertyTypes = ContentCheckElementInstanceSnapshot.IndexPropertyTypes(elementType);
        var candidates = instance.Values.Where(v => string.Equals(v.Alias, alias, StringComparison.OrdinalIgnoreCase));
        propertyTypes.TryGetValue(alias, out var propertyType);
        return ContentCheckElementInstanceSnapshot.SelectValue(candidates, propertyType, culture, segment, defaultCulture);
    }

    // A sibling goes to the writer as text: a Rich Text one is its markup's text, any other is kept as it is.
    private static string? SiblingText(string editorAlias, string? stored)
        => ContentCheckRichTextValue.IsRichText(editorAlias) ? ContentCheckRichTextValue.PlainTextOf(stored) : stored;

    // A block's rich text value is read as a JSON object; a field's stored form is its JSON text.
    private static string? ToStoredString(object? value)
        => value switch
        {
            null => null,
            string text => text,
            JsonNode node => node.ToJsonString(),
            _ => value.ToString(),
        };

    private async Task<ContentCheckFieldLookupResult> BuildAsync(
        IPropertyType propertyType,
        string editorAlias,
        string? value,
        string? culture,
        string? segment,
        IReadOnlyList<KeyValuePair<string, string>> otherFields)
    {
        if (!_supportedEditors.Contains(editorAlias))
        {
            return ContentCheckFieldLookupResult.Unsupported;
        }

        int? maxLength = null;
        if (_limitedEditors.Contains(editorAlias))
        {
            var schema = await _schemaService.GetSchemaAsync(propertyType.DataTypeKey);
            if (schema.Success
                && schema.Result.JsonSchema?["maxLength"] is JsonValue limit
                && limit.TryGetValue<int>(out var parsed))
            {
                maxLength = parsed;
            }
        }

        return ContentCheckFieldLookupResult.Found(new ContentCheckLocatedField(
            propertyType.Alias, value, culture, segment, editorAlias, propertyType.DataTypeKey, maxLength, propertyType.Name, otherFields, propertyType.VariesByCulture()));
    }
}
