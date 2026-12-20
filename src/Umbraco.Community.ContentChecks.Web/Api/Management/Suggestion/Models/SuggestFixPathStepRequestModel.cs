using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Models;

/// <summary>
/// One block on the way from the page down to a field.
/// </summary>
public class SuggestFixPathStepRequestModel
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
}
