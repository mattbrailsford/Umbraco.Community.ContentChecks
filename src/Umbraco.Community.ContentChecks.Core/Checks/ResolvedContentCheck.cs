namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// The runtime-resolved counterpart of a persisted policy check — same concept, one lifecycle
/// stage later: the check type alias has been resolved to a real <see cref="IContentCheck"/> instance.
/// </summary>
public sealed class ResolvedContentCheck
{
    /// <summary>
    /// The persisted check's own durable identity — see <see cref="Policies.ContentCheckPolicyCheck.Key"/>.
    /// Distinguishes two checks that run the same <see cref="CheckType"/> at the same location with
    /// different <see cref="Config"/> (e.g. two "required property" checks testing different
    /// properties), which <see cref="CheckType"/>'s alias plus a location path alone can't tell apart.
    /// </summary>
    public required Guid CheckKey { get; init; }

    /// <summary>
    /// The check type to run.
    /// </summary>
    public required IContentCheck CheckType { get; init; }

    /// <summary>
    /// The check's own display title, if an editor gave it one — see
    /// <see cref="Policies.ContentCheckPolicyCheck.Name"/>. <c>null</c> means callers should fall
    /// back to the check type's <see cref="IContentCheck.Name"/>.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The check type's configuration for this check.
    /// </summary>
    public required ContentCheckConfig Config { get; init; }

    /// <summary>
    /// How important a failure of this check is. Defaults to <see cref="RequirementLevel.Recommended"/>.
    /// </summary>
    public RequirementLevel RequirementLevel { get; init; } = RequirementLevel.Recommended;

    /// <summary>
    /// How a <see cref="ContentCheckStatus.NotEvaluated"/> result from this check should be treated
    /// by a gate — see docs/guard-spec.md. Carried through to <see cref="ContentCheckReportEntry"/>
    /// so it's still available once a run's report is stored, not resolved again at gate time.
    /// </summary>
    public Policies.ContentCheckNotEvaluatedPolicy NotEvaluatedPolicy { get; init; } = Policies.ContentCheckNotEvaluatedPolicy.FailOpen;
}
