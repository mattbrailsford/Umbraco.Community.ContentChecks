using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;

/// <summary>
/// One property a summary row points at, with its full path so a later "fix" action can open it.
/// </summary>
public class CheckSummaryPlaceResponseModel
{
    /// <summary>
    /// The alias of the property, inside the last block of <see cref="Path"/> when there is one.
    /// Empty for a place that is only an <see cref="Element"/> of the rendered page.
    /// </summary>
    [Required]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>
    /// The culture the result was for, if any.
    /// </summary>
    public string? Culture { get; set; }

    /// <summary>
    /// The segment the result was for, if any.
    /// </summary>
    public string? Segment { get; set; }

    /// <summary>
    /// Whether a fix can be suggested for this place.
    /// </summary>
    public bool CanSuggest { get; set; }

    /// <summary>
    /// The alias of the tab holding the top-level property, if it has one.
    /// </summary>
    public string? TabAlias { get; set; }

    /// <summary>
    /// The name of the tab holding the top-level property, if it has one.
    /// </summary>
    public string? TabName { get; set; }

    /// <summary>
    /// The property's name as the editor sees it, if known.
    /// </summary>
    public string? FieldName { get; set; }

    /// <summary>
    /// The blocks to open to reach the property, outermost first. Empty for a top-level property.
    /// </summary>
    [Required]
    public IReadOnlyList<CheckSummaryPathStepResponseModel> Path { get; set; } = [];

    /// <summary>
    /// A per-place line shown when the row is expanded.
    /// </summary>
    public string? Advice { get; set; }

    /// <summary>
    /// A short plain-text line naming the item the place is about, such as a heading's text.
    /// Never markup.
    /// </summary>
    public string? Quote { get; set; }

    /// <summary>
    /// The element of the rendered page the problem is on, if the criterion named one.
    /// </summary>
    public CheckSummaryPlaceElementResponseModel? Element { get; set; }
}
