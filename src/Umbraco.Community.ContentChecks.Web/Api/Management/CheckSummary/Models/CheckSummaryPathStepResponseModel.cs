using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;

/// <summary>
/// One block on the way to a property.
/// </summary>
public class CheckSummaryPathStepResponseModel
{
    /// <summary>
    /// The alias of the block property.
    /// </summary>
    [Required]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>
    /// The key of the block's element.
    /// </summary>
    public Guid ElementKey { get; set; }

    /// <summary>
    /// The block property's name as the editor sees it.
    /// </summary>
    [Required]
    public string PropertyName { get; set; } = string.Empty;

    /// <summary>
    /// The block's label template from its configuration, if it has one.
    /// </summary>
    public string? LabelTemplate { get; set; }

    /// <summary>
    /// The label to show when the template gives none.
    /// </summary>
    [Required]
    public string FallbackLabel { get; set; } = string.Empty;
}
