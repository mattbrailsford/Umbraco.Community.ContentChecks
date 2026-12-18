using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Models;

/// <summary>
/// Asks for a suggested value for one field, as it is in the editor now.
/// </summary>
public class SuggestFixRequestModel
{
    /// <summary>
    /// The key of the page.
    /// </summary>
    public Guid ContentKey { get; set; }

    /// <summary>
    /// The culture being edited, or <c>null</c> for an invariant page.
    /// </summary>
    public string? Culture { get; set; }

    /// <summary>
    /// The segment being edited, or <c>null</c>.
    /// </summary>
    public string? Segment { get; set; }

    /// <summary>
    /// The alias of the field itself.
    /// </summary>
    [Required]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>
    /// The blocks from the page down to the field, outermost first. Empty when the field is on the page.
    /// </summary>
    [Required]
    public IReadOnlyList<SuggestFixPathStepRequestModel> Path { get; set; } = [];

    /// <summary>
    /// The open page's value of the top-level field: the first block's property, or the field itself
    /// when the path is empty. Plain text for a text field, the editor's JSON for rich text or blocks.
    /// </summary>
    public object? RootValue { get; set; }

    /// <summary>
    /// The values already shown, so the next one is different.
    /// </summary>
    [Required]
    public IReadOnlyList<string> EarlierSuggestions { get; set; } = [];
}
