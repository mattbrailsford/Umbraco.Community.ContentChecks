using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// The root page's snapshot with one property value replaced by a <see cref="ContentCheckValueOverride"/>.
/// Everything else reads from the saved page. Reports no <see cref="ContentStamp"/>, so a result
/// for the trial value is never cached or mistaken for one for the saved page.
/// </summary>
internal sealed class ContentCheckOverriddenSnapshot : IContentCheckSnapshot
{
    private readonly IContent _content;
    private readonly ContentCheckSnapshot _inner;
    private readonly ContentCheckValueOverride _override;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckOverriddenSnapshot"/> class.
    /// </summary>
    /// <param name="content">The saved page.</param>
    /// <param name="valueOverride">The value to read in place of the saved one.</param>
    public ContentCheckOverriddenSnapshot(IContent content, ContentCheckValueOverride valueOverride)
    {
        _content = content;
        _inner = new ContentCheckSnapshot(content);
        _override = valueOverride;
    }

    /// <inheritdoc />
    public Guid Key => _inner.Key;

    /// <inheritdoc />
    public string ContentTypeAlias => _inner.ContentTypeAlias;

    /// <inheritdoc />
    public int? VersionId => _inner.VersionId;

    /// <inheritdoc />
    public string? ContentStamp => null;

    /// <inheritdoc />
    public string? GetName(string? culture) => _inner.GetName(culture);

    /// <inheritdoc />
    public bool HasProperty(string alias) => _inner.HasProperty(alias);

    /// <inheritdoc />
    public string? GetPropertyName(string alias) => _inner.GetPropertyName(alias);

    /// <inheritdoc />
    public TValue? GetValue<TValue>(string alias, string? culture = null, string? segment = null)
    {
        if (_content.Properties.TryGetValue(alias, out var property)
            && _override.AppliesTo(
                alias,
                property.PropertyType.VariesByCulture() ? culture : null,
                property.PropertyType.VariesBySegment() ? segment : null))
        {
            // Converted like the saved page's own value is (a number read from its text, for example).
            var converted = _override.Value.TryConvertTo<TValue>();
            return converted.Success ? converted.Result : default;
        }

        return _inner.GetValue<TValue>(alias, culture, segment);
    }

    /// <inheritdoc />
    public IReadOnlyList<ContentCheckPropertyValue> GetPropertyValues(string? culture, string? segment)
    {
        var values = _inner.GetPropertyValues(culture, segment).ToList();
        if (!_content.Properties.TryGetValue(_override.PropertyAlias, out var property)
            || !_override.AppliesTo(
                property.Alias,
                property.PropertyType.VariesByCulture() ? culture : null,
                property.PropertyType.VariesBySegment() ? segment : null))
        {
            return values;
        }

        var replacement = new ContentCheckPropertyValue
        {
            Alias = property.Alias,
            PropertyEditorAlias = property.PropertyType.PropertyEditorAlias,
            Culture = _override.Culture,
            Segment = _override.Segment,
            Value = _override.Value,
        };

        var index = values.FindIndex(v => string.Equals(v.Alias, property.Alias, StringComparison.OrdinalIgnoreCase));
        if (index >= 0)
        {
            values[index] = replacement;
        }
        else
        {
            values.Add(replacement);
        }

        return values;
    }
}
