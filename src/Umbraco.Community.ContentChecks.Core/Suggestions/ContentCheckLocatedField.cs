namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// A field a suggestion can be written for, as read from a page's value.
/// </summary>
/// <param name="PropertyAlias">The field's property alias.</param>
/// <param name="Value">The field's current value, in its stored form.</param>
/// <param name="Culture">The culture the value is for, or null for an invariant property.</param>
/// <param name="Segment">The segment the value is for, or null for an unsegmented property.</param>
/// <param name="EditorAlias">The alias of the property editor the field uses.</param>
/// <param name="DataTypeKey">The key of the field's data type.</param>
/// <param name="MaxLength">The most characters the data type allows, or null when it sets no limit
/// (and always null for Rich Text).</param>
/// <param name="FieldName">The field's display name.</param>
/// <param name="OtherFields">The other text fields of the same page or block that have a value, as name and
/// text pairs. A Rich Text field's text has its tags dropped.</param>
/// <param name="VariesByCulture">Whether the field's property varies by culture, so a suggestion needs a culture.</param>
internal sealed record ContentCheckLocatedField(
    string PropertyAlias,
    string? Value,
    string? Culture,
    string? Segment,
    string EditorAlias,
    Guid DataTypeKey,
    int? MaxLength,
    string FieldName = "",
    IReadOnlyList<KeyValuePair<string, string>>? OtherFields = null,
    bool VariesByCulture = false);
