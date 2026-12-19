using System.Text.Json;
using System.Text.Json.Nodes;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Policies.Elements;

/// <summary>
/// An <see cref="IContentCheckSnapshot"/> adapter over a discovered <see cref="ContentCheckElementInstance"/>
/// (one nested element, from any registered <see cref="IContentCheckElementSource"/> — not only
/// the built-in Block List/Grid sources). <see cref="VersionId"/> is the *root* content item's own
/// version, since a nested element has no persisted version of its own — reported for provenance,
/// never used for freshness (see <see cref="ContentStamp"/>).
/// </summary>
internal sealed class ContentCheckElementInstanceSnapshot : IContentCheckSnapshot
{
    private readonly ContentCheckElementInstance _instance;
    private readonly string? _defaultCulture;
    private readonly bool _isTrial;
    private readonly Lazy<IReadOnlyDictionary<string, IPropertyType>> _propertyTypes;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckElementInstanceSnapshot"/> class.
    /// </summary>
    /// <param name="instance">The discovered element instance to wrap.</param>
    /// <param name="rootVersionId">The root content item's own version id, for reporting.</param>
    /// <param name="elementType">The instance's element type, for property display names. Already
    /// loaded once per type by the resolution pass, so it is never fetched per block.</param>
    /// <param name="defaultCulture">The default language's ISO code, read for a culture-variant property
    /// when no culture is requested.</param>
    /// <param name="isTrial">True when the instance comes from an in-memory trial value: the snapshot
    /// then reports no <see cref="ContentStamp"/>, so no result for it is cached.</param>
    public ContentCheckElementInstanceSnapshot(
        ContentCheckElementInstance instance,
        int? rootVersionId,
        IContentTypeComposition? elementType = null,
        string? defaultCulture = null,
        bool isTrial = false)
    {
        _isTrial = isTrial;
        _instance = instance;
        _defaultCulture = defaultCulture;
        _propertyTypes = new Lazy<IReadOnlyDictionary<string, IPropertyType>>(() => IndexPropertyTypes(elementType));
        VersionId = rootVersionId;
    }

    /// <inheritdoc />
    public Guid Key => _instance.Key;

    /// <inheritdoc />
    public string ContentTypeAlias => _instance.ContentTypeAlias;

    /// <inheritdoc />
    public int? VersionId { get; }

    /// <inheritdoc />
    /// <remarks>
    /// Hashes this element's own values rather than inheriting the root document's stamp. Both
    /// would be correct — the root's stamp moves whenever any block changes — but inheriting it
    /// invalidates every block on the page whenever any one of them is edited. Stamping per element
    /// means a page of twenty Testimonials re-evaluates only the one that actually changed, which
    /// matters most for exactly the case it's most expensive to get wrong: a Metered check on a
    /// component that appears many times (see the overview's cascading-cost open question).
    /// </remarks>
    public string? ContentStamp => _isTrial
        ? null
        : ContentCheckValueStamp.Compute(_instance.Values.Select(v => (v.Alias, v.Culture, v.Segment, v.Value)));

    /// <inheritdoc />
    public bool HasProperty(string alias)
        => _instance.Values.Any(v => string.Equals(v.Alias, alias, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public string? GetPropertyName(string alias)
        => _propertyTypes.Value.TryGetValue(alias, out var propertyType) ? propertyType.Name : null;

    /// <inheritdoc />
    /// <remarks>
    /// Narrows with <see cref="SelectValue"/>, the rule <see cref="GetValue{TValue}"/> uses, including
    /// the default language when no culture is requested for a culture-variant property.
    /// </remarks>
    public IReadOnlyList<ContentCheckPropertyValue> GetPropertyValues(string? culture, string? segment)
    {
        var result = new List<ContentCheckPropertyValue>();
        foreach (var group in _instance.Values.GroupBy(v => v.Alias, StringComparer.OrdinalIgnoreCase))
        {
            _propertyTypes.Value.TryGetValue(group.Key, out var propertyType);
            var match = SelectValue(group, propertyType, culture, segment, _defaultCulture);
            if (match is not null)
            {
                result.Add(new ContentCheckPropertyValue
                {
                    Alias = match.Alias,
                    PropertyEditorAlias = match.PropertyEditorAlias,
                    Culture = match.Culture,
                    Segment = match.Segment,
                    Value = match.Value,
                });
            }
        }

        return result;
    }

    /// <inheritdoc />
    public TValue? GetValue<TValue>(string alias, string? culture = null, string? segment = null)
    {
        _propertyTypes.Value.TryGetValue(alias, out var propertyType);
        var match = SelectValue(
            _instance.Values.Where(v => string.Equals(v.Alias, alias, StringComparison.OrdinalIgnoreCase)),
            propertyType,
            culture,
            segment,
            _defaultCulture);

        return match?.Value is TValue typed ? typed : AsText<TValue>(match?.Value);
    }

    // Umbraco reads a block's Rich Text (and other JSON) value as a JSON node or element, where the saved
    // page gives its text. Text is asked for as its JSON text, or the string it holds.
    private static TValue? AsText<TValue>(object? value)
    {
        var text = value switch
        {
            JsonValue node when node.TryGetValue<string>(out var inner) => inner,
            JsonNode node => node.ToJsonString(),
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
            JsonElement element => element.GetRawText(),
            _ => null,
        };
        return text is TValue converted ? converted : default;
    }

    /// <summary>
    /// Picks the one stored value of a property for the requested culture/segment, narrowing both
    /// by the property's variance (null when it is invariant). When no culture is requested but the
    /// property varies by culture, the default language's value is taken. With an unknown property
    /// type, falls back to the invariant value.
    /// </summary>
    /// <param name="values">The stored values of one property alias.</param>
    /// <param name="propertyType">The property's type, or null when unknown.</param>
    /// <param name="culture">The requested culture, or null.</param>
    /// <param name="segment">The requested segment, or null.</param>
    /// <param name="defaultCulture">The default language's ISO code, or null when unknown.</param>
    /// <returns>The matching value, or null.</returns>
    internal static ContentCheckElementPropertyValue? SelectValue(
        IEnumerable<ContentCheckElementPropertyValue> values,
        IPropertyType? propertyType,
        string? culture,
        string? segment,
        string? defaultCulture = null)
    {
        var all = values.ToList();
        if (propertyType is null)
        {
            return all.FirstOrDefault(v => v.Culture == culture && v.Segment == segment)
                ?? all.FirstOrDefault(v => v.Culture is null && v.Segment is null);
        }

        var wantedCulture = propertyType.VariesByCulture() ? culture : null;
        var wantedSegment = propertyType.VariesBySegment() ? segment : null;
        var match = all.FirstOrDefault(v => v.Culture == wantedCulture && v.Segment == wantedSegment);
        if (match is null && propertyType.VariesByCulture() && culture is null && defaultCulture is not null)
        {
            match = all.FirstOrDefault(v =>
                v.Segment == wantedSegment && string.Equals(v.Culture, defaultCulture, StringComparison.OrdinalIgnoreCase));
        }

        return match;
    }

    /// <summary>
    /// Indexes an element type's property types by alias (case-insensitive), so a lookup per value
    /// doesn't rescan the composition's property types each time.
    /// </summary>
    /// <param name="elementType">The element type, or null when it couldn't be loaded.</param>
    /// <returns>The property types by alias; empty when there is no element type.</returns>
    internal static IReadOnlyDictionary<string, IPropertyType> IndexPropertyTypes(IContentTypeComposition? elementType)
    {
        var index = new Dictionary<string, IPropertyType>(StringComparer.OrdinalIgnoreCase);
        if (elementType is null)
        {
            return index;
        }

        foreach (var propertyType in elementType.CompositionPropertyTypes)
        {
            index.TryAdd(propertyType.Alias, propertyType);
        }

        return index;
    }
}
