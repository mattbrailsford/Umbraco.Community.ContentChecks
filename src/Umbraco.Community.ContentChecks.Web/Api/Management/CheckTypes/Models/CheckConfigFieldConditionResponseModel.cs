using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckTypes.Models;

/// <summary>
/// When a config field shows: only while the field with <see cref="Key"/> has one of <see cref="Values"/>.
/// </summary>
public class CheckConfigFieldConditionResponseModel
{
    /// <summary>
    /// The key of the field that controls the visibility.
    /// </summary>
    [Required]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// The values of that field that make the field visible.
    /// </summary>
    [Required]
    public IReadOnlyList<object> Values { get; set; } = [];
}
