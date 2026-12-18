using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// An <see cref="IContentCheckSnapshot"/> backed by an in-memory dictionary rather than a real
/// <see cref="Umbraco.Cms.Core.Models.IContent"/>. Represents content with no persisted version
/// yet — an unsaved editor draft, a Draft Set's pending state — which is exactly the case
/// <see cref="IContentCheckSnapshot.VersionId"/> being <c>null</c> exists for. Also the natural
/// test double for exercising checks without a real Umbraco content item.
/// </summary>
public sealed class InMemoryContentCheckSnapshot : IContentCheckSnapshot
{
    private readonly Dictionary<(string Alias, string? Culture, string? Segment), object?> _values = [];
    private readonly Dictionary<string, string> _propertyNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _propertyEditorAliases = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _declaredProperties = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Initializes a new instance of the <see cref="InMemoryContentCheckSnapshot"/> class.
    /// </summary>
    /// <param name="key">The content item's durable identity.</param>
    /// <param name="contentTypeAlias">The content type alias.</param>
    public InMemoryContentCheckSnapshot(Guid key, string contentTypeAlias)
    {
        Key = key;
        ContentTypeAlias = contentTypeAlias;
    }

    /// <inheritdoc />
    public Guid Key { get; }

    /// <inheritdoc />
    public string ContentTypeAlias { get; }

    /// <inheritdoc />
    public int? VersionId => null;

    /// <inheritdoc />
    /// <remarks>
    /// Hashes the values this snapshot holds. Having no persisted version used to mean skipping the
    /// cache entirely — the stated reason being that there's no generic way to enumerate a
    /// snapshot's values to hash. That's true of the runner, which can only read a property it
    /// already knows the alias of, and false of the snapshot, which is the thing holding them. So
    /// unsaved editor state and Draft Set pending content are cacheable after all, and correctly:
    /// the stamp moves the moment any value does.
    /// </remarks>
    public string? ContentStamp => ContentCheckValueStamp.Compute(
        _values.Select(v => (v.Key.Alias, v.Key.Culture, v.Key.Segment, v.Value)));

    /// <inheritdoc />
    public bool HasProperty(string alias) => _declaredProperties.Contains(alias);

    /// <inheritdoc />
    public string? GetPropertyName(string alias)
        => _propertyNames.TryGetValue(alias, out var name) ? name : null;

    /// <inheritdoc />
    public TValue? GetValue<TValue>(string alias, string? culture = null, string? segment = null)
        => _values.TryGetValue((alias, culture, segment), out var value) && value is TValue typed
            ? typed
            : default;

    /// <inheritdoc />
    /// <remarks>
    /// Holds no property variance, so a property's value is the one stored for exactly the requested
    /// culture and segment, else its invariant one.
    /// </remarks>
    public IReadOnlyList<ContentCheckPropertyValue> GetPropertyValues(string? culture, string? segment)
        => _values
            .GroupBy(v => v.Key.Alias, StringComparer.OrdinalIgnoreCase)
            .Select(group => ContentCheckElementInstanceSnapshot.SelectValue(
                group.Select(v => new ContentCheckElementPropertyValue
                {
                    Alias = v.Key.Alias,
                    Culture = v.Key.Culture,
                    Segment = v.Key.Segment,
                    Value = v.Value,
                    PropertyEditorAlias = _propertyEditorAliases.TryGetValue(v.Key.Alias, out var editor) ? editor : null,
                }),
                null,
                culture,
                segment))
            .OfType<ContentCheckElementPropertyValue>()
            .Select(ToPropertyValue)
            .ToList();

    /// <summary>
    /// Sets the property editor alias of a property, as <see cref="IContentCheckSnapshot.GetPropertyValues(string?, string?)"/> returns it.
    /// </summary>
    /// <param name="alias">The property alias.</param>
    /// <param name="propertyEditorAlias">The property editor alias.</param>
    /// <returns>This instance, for chaining.</returns>
    public InMemoryContentCheckSnapshot SetPropertyEditorAlias(string alias, string propertyEditorAlias)
    {
        _propertyEditorAliases[alias] = propertyEditorAlias;
        return this;
    }

    /// <summary>
    /// Declares a property and sets its value for the given variant.
    /// </summary>
    /// <param name="alias">The property alias.</param>
    /// <param name="value">The value to set.</param>
    /// <param name="culture">The culture this value is for, or <c>null</c> for an invariant property.</param>
    /// <param name="segment">The segment this value is for, or <c>null</c> for an unsegmented property.</param>
    /// <returns>This instance, for chaining.</returns>
    public InMemoryContentCheckSnapshot SetValue(string alias, object? value, string? culture = null, string? segment = null)
    {
        _declaredProperties.Add(alias);
        _values[(alias, culture, segment)] = value;
        return this;
    }

    /// <summary>
    /// Sets the editor-facing name of a property, as <see cref="IContentCheckSnapshot.GetPropertyName"/> returns it.
    /// </summary>
    /// <param name="alias">The property alias.</param>
    /// <param name="name">The display name.</param>
    /// <returns>This instance, for chaining.</returns>
    public InMemoryContentCheckSnapshot SetPropertyName(string alias, string name)
    {
        _propertyNames[alias] = name;
        return this;
    }

    private static ContentCheckPropertyValue ToPropertyValue(ContentCheckElementPropertyValue v) => new()
    {
        Alias = v.Alias,
        PropertyEditorAlias = v.PropertyEditorAlias,
        Culture = v.Culture,
        Segment = v.Segment,
        Value = v.Value,
    };
}
