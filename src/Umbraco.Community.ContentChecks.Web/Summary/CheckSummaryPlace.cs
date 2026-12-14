namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// One property a summary row points at, with its full path so a later "fix" action can open it.
/// </summary>
internal sealed class CheckSummaryPlace
{
    /// <summary>
    /// Gets the alias of the property, inside the last block of <see cref="Path"/> when there is one.
    /// </summary>
    public required string PropertyAlias { get; init; }

    /// <summary>
    /// Gets the culture the result was for, if any.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// Gets the alias of the tab holding the top-level property, if it has one.
    /// </summary>
    public string? TabAlias { get; init; }

    /// <summary>
    /// Gets the blocks to open to reach the property, outermost first. Empty for a top-level property.
    /// </summary>
    public IReadOnlyList<CheckSummaryPathStep> Path { get; init; } = [];

    /// <summary>
    /// Gets a per-place line shown when the row is expanded.
    /// </summary>
    public string? Advice { get; init; }
}

/// <summary>
/// One block on the way to a property.
/// </summary>
internal sealed class CheckSummaryPathStep
{
    /// <summary>
    /// Gets the alias of the block property.
    /// </summary>
    public required string PropertyAlias { get; init; }

    /// <summary>
    /// Gets the key of the block's element.
    /// </summary>
    public required Guid ElementKey { get; init; }

    /// <summary>
    /// Gets the block's label template from its configuration. Null: the location step does not carry it.
    /// </summary>
    public string? LabelTemplate { get; init; }

    /// <summary>
    /// Gets the label to show when the template gives none.
    /// </summary>
    public required string FallbackLabel { get; init; }
}
