namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// One stored value of one property on an <see cref="IContentCheckSnapshot"/>, as listed by
/// <see cref="IContentCheckSnapshot.GetPropertyValues(string?, string?)"/>. The culture and segment are the ones the value was
/// stored under.
/// </summary>
public sealed class ContentCheckPropertyValue
{
    /// <summary>
    /// The property alias.
    /// </summary>
    public required string Alias { get; init; }

    /// <summary>
    /// The alias of the property editor the property uses, or <c>null</c> when it isn't known.
    /// </summary>
    public string? PropertyEditorAlias { get; init; }

    /// <summary>
    /// The culture this value is for, or <c>null</c> for an invariant property.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// The segment this value is for, or <c>null</c> for an unsegmented property.
    /// </summary>
    public string? Segment { get; init; }

    /// <summary>
    /// The raw editorial value, as the property editor stores it.
    /// </summary>
    public object? Value { get; init; }
}
