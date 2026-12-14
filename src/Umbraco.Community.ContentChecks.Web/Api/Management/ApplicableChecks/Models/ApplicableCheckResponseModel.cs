using System.ComponentModel.DataAnnotations;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.ApplicableChecks.Models;

/// <summary>
/// One resolved check within an <see cref="ApplicablePolicyMatchResponseModel"/> — enough for a
/// pending row before anything has run: which check, and how strictly it's enforced. The check's
/// own config isn't included here — this endpoint answers "what applies and why", not "how is it
/// configured," which is the policy editor's job, not the per-item panel's.
/// </summary>
public class ApplicableCheckResponseModel
{
    /// <summary>
    /// The check's own durable identity — not the config itself, just enough for the client to
    /// tell two checks apart that both run the same check type at the same location with different
    /// config (e.g. two "required property" checks testing different properties), and to match a
    /// result back to the exact check that produced it once a run completes.
    /// </summary>
    public Guid CheckKey { get; set; }

    /// <summary>
    /// The alias of the check type this check runs.
    /// </summary>
    [Required]
    public string CheckTypeAlias { get; set; } = string.Empty;

    /// <summary>
    /// The display name of the check type this check runs.
    /// </summary>
    [Required]
    public string CheckTypeName { get; set; } = string.Empty;

    /// <summary>
    /// The check's own editor-supplied display title, e.g. "Meta description required" -- <c>null</c>
    /// if the editor never gave it one, in which case a client should fall back to
    /// <see cref="CheckTypeName"/>.
    /// </summary>
    public string? CheckName { get; set; }

    /// <summary>
    /// How important a failure of this check is.
    /// </summary>
    public RequirementLevel RequirementLevel { get; set; }
}
