using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Policies.Models;

/// <summary>
/// One check within a policy — shared shape for both request and response.
/// </summary>
public class PolicyCheckModel
{
    /// <summary>
    /// The check's own durable identity, distinct from the owning policy's <c>Key</c> — needed so a
    /// result can be matched back to the exact check that produced it even when two checks run the
    /// same check at the same location with different config. On a request, an empty/omitted
    /// value means "this is a new check" and a fresh one is assigned; an existing check being edited
    /// should round-trip whatever value it was given in the response it came from.
    /// </summary>
    public Guid Key { get; set; }

    /// <summary>
    /// The alias of the code-registered check type this check runs.
    /// </summary>
    [Required]
    public string CheckTypeAlias { get; set; } = string.Empty;

    /// <summary>
    /// An editor-supplied display title for this check, e.g. "Meta description required" -- <c>null</c>
    /// falls back to the check type's own generic name (e.g. "Required property") wherever this
    /// check's title is shown.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The check type's configuration for this check, or <c>null</c> if it takes none.
    /// </summary>
    public JsonElement? Config { get; set; }

    /// <summary>
    /// How important a failure of this check is. Doesn't decide whether it blocks anything; that is
    /// decided by a Guard.
    /// </summary>
    public RequirementLevel RequirementLevel { get; set; } = RequirementLevel.Recommended;

    /// <summary>
    /// How a <c>NotEvaluated</c> result from this check should be treated by a gate.
    /// </summary>
    public ContentCheckNotEvaluatedPolicy NotEvaluatedPolicy { get; set; } = ContentCheckNotEvaluatedPolicy.FailOpen;
}
