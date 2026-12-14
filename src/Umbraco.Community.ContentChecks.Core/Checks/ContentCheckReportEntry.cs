namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// A log row describing what happened when one check ran. Not the same concept as the check
/// itself — a report is a list of entries, so this is named for the entry, not the check.
/// </summary>
public sealed class ContentCheckReportEntry
{
    /// <summary>
    /// The alias of the check type that ran.
    /// </summary>
    public required string CheckTypeAlias { get; init; }

    /// <summary>
    /// <see cref="ResolvedContentCheck.CheckKey"/> for the check that produced this entry —
    /// distinguishes two checks that both ran <see cref="CheckTypeAlias"/> at the same location with
    /// different config (e.g. two "required property" checks testing different properties).
    /// </summary>
    public required Guid CheckKey { get; init; }

    /// <summary>
    /// How important this check's failure is.
    /// </summary>
    public required RequirementLevel RequirementLevel { get; init; }

    /// <summary>
    /// How a <see cref="ContentCheckStatus.NotEvaluated"/> result from this check should be treated
    /// by a gate — see docs/guard-spec.md.
    /// </summary>
    public Policies.ContentCheckNotEvaluatedPolicy NotEvaluatedPolicy { get; init; } = Policies.ContentCheckNotEvaluatedPolicy.FailOpen;

    /// <summary>
    /// The result the check produced.
    /// </summary>
    public required ContentCheckResult Result { get; init; }

    /// <summary>
    /// How long the check took to run.
    /// </summary>
    public TimeSpan Elapsed { get; init; }
}
