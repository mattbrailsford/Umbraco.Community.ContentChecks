using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// One check finding that names a field and is still open (a warning or a failure).
/// </summary>
/// <param name="PropertyAlias">The field's property alias.</param>
/// <param name="Culture">The culture the finding is for, or null.</param>
/// <param name="Segment">The segment the finding is for, or null.</param>
/// <param name="CheckKey">The key of the policy check that found it.</param>
/// <param name="CheckTypeAlias">The alias of the check type that found it.</param>
/// <param name="Instruction">What the editor should do, in the check's own words.</param>
/// <param name="RequirementLevel">The check's level.</param>
/// <param name="Path">The blocks the check ran in, outermost first. Empty for the page itself.</param>
/// <param name="IsPageHtml">True when the check reads the saved page's HTML, so it can't judge a value that isn't saved.</param>
/// <param name="CriterionAlias">The alias of the criterion that failed, or null when the check has no criteria.</param>
/// <param name="Guidance">What the check requires, in its own words (a rubric, say), or null.</param>
internal sealed record ContentCheckOpenProblem(
    string PropertyAlias,
    string? Culture,
    string? Segment,
    Guid CheckKey,
    string CheckTypeAlias,
    string Instruction,
    RequirementLevel RequirementLevel,
    IReadOnlyList<ContentCheckLocationStep> Path,
    bool IsPageHtml = false,
    string? CriterionAlias = null,
    string? Guidance = null)
{
    /// <summary>
    /// Gets what identifies the finding across two runs: the check, and its criterion when it has
    /// them. Not the instruction, which a check may word differently for a different value.
    /// </summary>
    public (Guid CheckKey, string? CriterionAlias) Identity => (CheckKey, CriterionAlias);

    /// <summary>
    /// Turns the finding into what a writer is asked to fix. The one place that mapping lives.
    /// </summary>
    /// <returns>The problem for a writer request.</returns>
    public ContentCheckSuggestionProblem ToSuggestionProblem() => new(Instruction, RequirementLevel, Guidance);
}
