namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// One property a summary row points at, with its full path so a later "fix" action can open it.
/// </summary>
public sealed class CheckSummaryPlace
{
    /// <summary>
    /// Gets the alias of the property, inside the last block of <see cref="Path"/> when there is one.
    /// Empty for a place that is only an <see cref="Element"/> of the rendered page, such as the page head.
    /// </summary>
    public required string PropertyAlias { get; init; }

    /// <summary>
    /// Gets the culture the result was for, if any.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// Gets the segment the result was for, if any.
    /// </summary>
    public string? Segment { get; init; }

    /// <summary>
    /// Gets a value saying whether a fix can be suggested for the place: a writer is available, the
    /// place names one Textbox, Textarea or Rich Text field, and at least one of that field's open
    /// problems can be re-checked without saving (not only page-HTML ones).
    /// </summary>
    public bool CanSuggest { get; init; }

    /// <summary>
    /// Gets the alias of the tab holding the top-level property, if it has one.
    /// </summary>
    public string? TabAlias { get; init; }

    /// <summary>
    /// Gets the name of the tab holding the top-level property, if it has one.
    /// </summary>
    public string? TabName { get; init; }

    /// <summary>
    /// Gets the name of the property as the editor sees it (the property type's name), or <c>null</c> when it is not known.
    /// </summary>
    public string? FieldName { get; init; }

    /// <summary>
    /// Gets the blocks to open to reach the property, outermost first. Empty for a top-level property.
    /// </summary>
    public IReadOnlyList<CheckSummaryPathStep> Path { get; init; } = [];

    /// <summary>
    /// Gets the element of the rendered page the problem is on (a locator and a snippet), if the criterion named one.
    /// </summary>
    public CheckSummaryPlaceElement? Element { get; init; }

    /// <summary>
    /// Gets a per-place line shown when the row is expanded.
    /// </summary>
    public string? Advice { get; init; }

    /// <summary>
    /// Gets a short plain-text line naming the item the place is about (a heading's text, a link's
    /// text and target, an image's file name), or <c>null</c> when there is nothing sensible.
    /// </summary>
    public string? Quote { get; init; }
}

/// <summary>
/// One block on the way to a property.
/// </summary>
public sealed class CheckSummaryPathStep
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
    /// Gets the block property's name as the editor sees it.
    /// </summary>
    public required string PropertyName { get; init; }

    /// <summary>
    /// Gets the block's label template from its configuration. Null: the location step does not carry it.
    /// </summary>
    public string? LabelTemplate { get; init; }

    /// <summary>
    /// Gets the label to show when the template gives none.
    /// </summary>
    public required string FallbackLabel { get; init; }
}

/// <summary>
/// The element of the rendered page a place points at.
/// </summary>
public sealed class CheckSummaryPlaceElement
{
    /// <summary>
    /// Gets the locator of the element, such as a CSS-style selector.
    /// </summary>
    public required string Locator { get; init; }

    /// <summary>
    /// Gets a short snippet of the element's markup.
    /// </summary>
    public required string Snippet { get; init; }
}
