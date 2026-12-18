namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Says when a field shows: only while another field's current value is one of <see cref="Values"/>.
/// </summary>
internal sealed class ContentCheckFieldCondition
{
    /// <summary>
    /// Gets the key of the field that controls the visibility.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the values of that field that make the field visible: <c>true</c> for a toggle, an
    /// option value for a dropdown, any other value for any other editor.
    /// </summary>
    public required IReadOnlyList<object> Values { get; init; }
}
