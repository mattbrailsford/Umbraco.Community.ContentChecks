namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// One top-level property value to use in place of the saved one when re-checking a page in
/// memory. Nothing is saved: the resolution pass reads this value for the page's own property, and
/// cascades into any blocks the new value holds.
/// </summary>
/// <param name="PropertyAlias">The page's top-level property alias.</param>
/// <param name="Culture">The culture the value is for, or null for an invariant property.</param>
/// <param name="Segment">The segment the value is for, or null for an unsegmented property.</param>
/// <param name="Value">The replacement value, in the property's stored (edited) form.</param>
internal sealed record ContentCheckValueOverride(string PropertyAlias, string? Culture, string? Segment, string? Value)
{
    /// <summary>
    /// Whether this override replaces the given property's value for the given variant.
    /// </summary>
    /// <param name="alias">The property alias.</param>
    /// <param name="culture">The culture, already narrowed by the property's variance.</param>
    /// <param name="segment">The segment, already narrowed by the property's variance.</param>
    /// <returns>True when alias, culture and segment all match.</returns>
    public bool AppliesTo(string alias, string? culture, string? segment)
        => string.Equals(PropertyAlias, alias, StringComparison.OrdinalIgnoreCase)
           && string.Equals(Culture, culture, StringComparison.OrdinalIgnoreCase)
           && string.Equals(Segment, segment, StringComparison.OrdinalIgnoreCase);
}
