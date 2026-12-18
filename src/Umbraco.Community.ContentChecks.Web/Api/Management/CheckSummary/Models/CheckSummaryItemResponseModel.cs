using System.ComponentModel.DataAnnotations;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;

/// <summary>
/// One row in the summary's Must fix or Suggestions list.
/// </summary>
public class CheckSummaryItemResponseModel
{
    /// <summary>
    /// The row's stable identity. Today it is the check's key.
    /// </summary>
    [Required]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// The key of the check that produced the result.
    /// </summary>
    public Guid CheckKey { get; set; }

    /// <summary>
    /// The alias of the check type that produced the result.
    /// </summary>
    [Required]
    public string CheckTypeAlias { get; set; } = string.Empty;

    /// <summary>
    /// What the editor should do, in plain words. Never empty.
    /// </summary>
    [Required]
    public string Instruction { get; set; } = string.Empty;

    /// <summary>
    /// Reference text the editor can open, such as a rubric. <c>null</c> when there is none.
    /// </summary>
    public string? Guidance { get; set; }

    /// <summary>
    /// Where the problem is, as names, in this order: the tab (when the field is on one), then for each block
    /// step the block property's name and the block's name, then the field's name (only for a field not inside
    /// a block). A merged row keeps only the part its places share.
    /// </summary>
    [Required]
    public IReadOnlyList<string> Where { get; set; } = [];

    /// <summary>
    /// The places the row points at. Empty for a result with no targets. When <see cref="IsWholePage"/> is true it holds only places that are an element of the rendered page, if any.
    /// </summary>
    [Required]
    public IReadOnlyList<CheckSummaryPlaceResponseModel> Places { get; set; } = [];

    /// <summary>
    /// Whether no place names a property, so the row is about the page as a whole.
    /// </summary>
    public bool IsWholePage { get; set; }

    /// <summary>
    /// Whether the instruction is an open sentence the Checks view finishes with the block's own name.
    /// </summary>
    public bool NamesBlock { get; set; }
}
