using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// One property value found by <see cref="ContentCheckFieldReader"/>, with where it was found.
/// </summary>
internal sealed class ContentCheckFieldValue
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
    /// The raw editorial value.
    /// </summary>
    public object? Value { get; init; }

    /// <summary>
    /// The nested blocks the value was found through, root first. Empty for the item's own property.
    /// </summary>
    public IReadOnlyList<ContentCheckLocationStep> Path { get; init; } = [];
}
