namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// One row in the summary's Must fix or Suggestions list.
/// </summary>
public sealed class CheckSummaryRow
{
    /// <summary>
    /// Gets the row's stable key: the check's key, or "checkKey:criterionAlias" for a criterion of a topic check.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the key of the check that produced the result.
    /// </summary>
    public required Guid CheckKey { get; init; }

    /// <summary>
    /// Gets the alias of the check type that produced the result.
    /// </summary>
    public required string CheckTypeAlias { get; init; }

    /// <summary>
    /// Gets what the editor should do, in plain words. Never empty.
    /// </summary>
    public required string Instruction { get; init; }

    /// <summary>
    /// Gets reference text the editor can open, such as a rubric. Null when there is none.
    /// </summary>
    public string? Guidance { get; init; }

    /// <summary>
    /// Gets where the problem is, as names, in this order: the tab (when the field is on one), then for each
    /// block step the block property's name and the block's name, then the field's name (only for a field not
    /// inside a block). Never aliases unless a name is missing. A merged row keeps only the part its places
    /// share. The Checks view reads this layout to draw block names with the block label.
    /// </summary>
    public IReadOnlyList<string> Where { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether the instruction is an open sentence ("Add an answer") that the
    /// Checks view finishes with the block's own name ("... to "Can I cancel any time?""). True for a
    /// single-place row inside a block, so the name can be drawn with the block label.
    /// </summary>
    public bool NamesBlock { get; init; }

    /// <summary>
    /// Gets the places the row points at. Empty for a result with no targets. When <see cref="IsWholePage"/> is true it holds only places that are an element of the rendered page, if any.
    /// </summary>
    public IReadOnlyList<CheckSummaryPlace> Places { get; init; } = [];

    /// <summary>
    /// Gets a value indicating whether no place names a property, so the row is about the page as a whole.
    /// </summary>
    public bool IsWholePage { get; init; }
}
