using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Models;

/// <summary>
/// The result of asking for a suggestion.
/// </summary>
public class SuggestFixResponseModel
{
    /// <summary>
    /// How the request ended.
    /// </summary>
    public SuggestFixStatus Status { get; set; }

    /// <summary>
    /// The field's new value, set for <see cref="SuggestFixStatus.Suggested"/>. Plain text, or the
    /// editor's JSON for rich text.
    /// </summary>
    public object? Value { get; set; }

    /// <summary>
    /// The field's value the suggestion was written from, in the same form as <see cref="Value"/>.
    /// </summary>
    public object? BasedOn { get; set; }

    /// <summary>
    /// The new value as plain text, or as HTML for rich text.
    /// </summary>
    public string? DisplayValue { get; set; }

    /// <summary>
    /// The instructions the new value fixes.
    /// </summary>
    [Required]
    public IReadOnlyList<string> Fixed { get; set; } = [];

    /// <summary>
    /// The instructions the new value doesn't fix.
    /// </summary>
    [Required]
    public IReadOnlyList<string> StillOpen { get; set; } = [];

    /// <summary>
    /// Problems in the page's HTML, which are only checked after Save.
    /// </summary>
    [Required]
    public IReadOnlyList<string> NotReChecked { get; set; } = [];

    /// <summary>
    /// What the AI needs to know, set for <see cref="SuggestFixStatus.Declined"/>.
    /// </summary>
    public string? Reason { get; set; }
}
