using System.Globalization;
using Umbraco.Cms.Core.Models;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// An <see cref="IContentCheckSnapshot"/> adapter over a real <see cref="IContent"/>. A one-line
/// delegation, since <see cref="IContentBase.GetValue{TValue}"/>/<see cref="IContentBase.HasProperty"/>
/// already have the exact shape this interface mirrors.
/// </summary>
public sealed class ContentCheckSnapshot : IContentCheckSnapshot
{
    /// <summary>
    /// Prefix on every stored content stamp. Bump it when a rule change means results stored under
    /// the old rules may be wrong, so they read as stale and re-evaluate (v2: culture/segment
    /// narrowed by property variance).
    /// </summary>
    internal const string RuleVersion = "v2:";

    private readonly IContent _content;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSnapshot"/> class.
    /// </summary>
    /// <param name="content">The content item to wrap.</param>
    public ContentCheckSnapshot(IContent content)
        => _content = content;

    /// <inheritdoc />
    public Guid Key => _content.Key;

    /// <inheritdoc />
    public string ContentTypeAlias => _content.ContentType.Alias;

    /// <inheritdoc />
    public int? VersionId => _content.VersionId;

    /// <inheritdoc />
    /// <remarks>
    /// Stamps from <see cref="IContentBase.UpdateDate"/>, which moves on every save — unlike
    /// <see cref="IContent.VersionId"/>, which doesn't (Umbraco updates a draft in place and only
    /// versions on publish). Deliberately not hashed and deliberately not combined with the version
    /// id: hashing a value that already discriminates exactly can only add collisions, and folding
    /// in the version id would force a needless re-evaluation of unchanged content every time a
    /// draft is published.
    /// </remarks>
    public string? ContentStamp => RuleVersion + _content.UpdateDate.Ticks.ToString(CultureInfo.InvariantCulture);

    /// <inheritdoc />
    public string? GetName(string? culture)
        => culture is not null && _content.ContentType.VariesByCulture()
            ? _content.GetCultureName(culture)
            : _content.Name;

    /// <inheritdoc />
    public bool HasProperty(string alias) => _content.HasProperty(alias);

    /// <inheritdoc />
    public string? GetPropertyName(string alias)
        => _content.Properties.TryGetValue(alias, out var property) ? property.PropertyType.Name : null;

    /// <inheritdoc />
    /// <remarks>
    /// Reads with the culture only when the property varies by culture, and with the segment only
    /// when it varies by segment. Reading an invariant property with a culture returns null.
    /// </remarks>
    public TValue? GetValue<TValue>(string alias, string? culture = null, string? segment = null)
        => _content.Properties.TryGetValue(alias, out var property)
            ? _content.GetValue<TValue>(
                alias,
                property.PropertyType.VariesByCulture() ? culture : null,
                property.PropertyType.VariesBySegment() ? segment : null)
            : _content.GetValue<TValue>(alias, culture, segment);

    /// <inheritdoc />
    /// <remarks>
    /// Narrows the culture and segment by each property's variance, like <see cref="GetValue{TValue}"/>.
    /// </remarks>
    public IReadOnlyList<ContentCheckPropertyValue> GetPropertyValues(string? culture, string? segment)
    {
        var result = new List<ContentCheckPropertyValue>();
        foreach (var property in _content.Properties)
        {
            var wantedCulture = property.PropertyType.VariesByCulture() ? culture : null;
            var wantedSegment = property.PropertyType.VariesBySegment() ? segment : null;
            var value = property.Values.FirstOrDefault(v =>
                string.Equals(v.Culture, wantedCulture, StringComparison.OrdinalIgnoreCase)
                && string.Equals(v.Segment, wantedSegment, StringComparison.OrdinalIgnoreCase));
            if (value is not null)
            {
                result.Add(new ContentCheckPropertyValue
                {
                    Alias = property.Alias,
                    PropertyEditorAlias = property.PropertyType.PropertyEditorAlias,
                    Culture = value.Culture,
                    Segment = value.Segment,
                    Value = value.EditedValue,
                });
            }
        }

        return result;
    }
}
