using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// One persisted check within a <see cref="ContentCheckPolicy"/> — a check type alias plus how it's
/// configured and how strictly it's enforced. The runtime-resolved counterpart, once the check
/// alias has been resolved to a real <see cref="IContentCheck"/> instance, is
/// <see cref="ResolvedContentCheck"/>.
/// </summary>
public sealed class ContentCheckPolicyCheck
{
    /// <summary>
    /// The check's own durable identity, distinct from <see cref="ContentCheckPolicy.Key"/> —
    /// needed because a policy can carry more than one check for the same
    /// <see cref="CheckTypeAlias"/> (e.g. two "required property" checks, each checking a different
    /// property). Without it, two such checks are indistinguishable downstream once results are
    /// only identified by check type alias and location. A check read from before this field existed
    /// deserializes to <see cref="Guid.Empty"/> — the persistence layer backfills a fresh value
    /// for those on read so every check ends up with a real identity.
    /// </summary>
    public Guid Key { get; set; } = Guid.NewGuid();

    /// <summary>
    /// The alias of the code-registered <see cref="IContentCheck"/> (the check type) this check runs.
    /// </summary>
    public required string CheckTypeAlias { get; set; }

    /// <summary>
    /// An editor-supplied display title for this specific check, e.g. "Meta description required" —
    /// distinct from the check type's own generic <see cref="IContentCheck.Name"/> (e.g. "Required
    /// property"), which says nothing about what this particular check instance is configured to
    /// check. <c>null</c> until an editor names it, in which case callers fall back to the check
    /// type's name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The check type's configuration for this check.
    /// </summary>
    public ContentCheckConfig Config { get; set; } = new();

    /// <summary>
    /// How important a failure of this check is. Doesn't decide whether it blocks anything; that is
    /// decided by a Guard (see <see cref="RequirementLevel"/>).
    /// </summary>
    public RequirementLevel RequirementLevel { get; set; } = RequirementLevel.Recommended;

    /// <summary>
    /// How a <c>NotEvaluated</c> result from this check should be treated by a gate.
    /// </summary>
    public ContentCheckNotEvaluatedPolicy NotEvaluatedPolicy { get; set; } = ContentCheckNotEvaluatedPolicy.FailOpen;
}
