using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;

/// <summary>
/// The element of the rendered page a place points at.
/// </summary>
public class CheckSummaryPlaceElementResponseModel
{
    /// <summary>
    /// The locator of the element, such as a CSS-style selector.
    /// </summary>
    [Required]
    public string Locator { get; set; } = string.Empty;

    /// <summary>
    /// A short snippet of the element's markup.
    /// </summary>
    [Required]
    public string Snippet { get; set; } = string.Empty;
}
