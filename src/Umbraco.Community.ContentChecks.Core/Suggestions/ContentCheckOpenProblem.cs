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
internal sealed record ContentCheckOpenProblem(
    string PropertyAlias,
    string? Culture,
    string? Segment,
    Guid CheckKey,
    string CheckTypeAlias,
    string Instruction,
    RequirementLevel RequirementLevel,
    IReadOnlyList<ContentCheckLocationStep> Path);
