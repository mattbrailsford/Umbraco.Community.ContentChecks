using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// One open problem a suggestion should fix.
/// </summary>
/// <param name="Instruction">The plain-language instruction the field breaks.</param>
/// <param name="RequirementLevel">How important the instruction is.</param>
/// <param name="Guidance">What the check requires, in its own words (a rubric, say), or null when the instruction says it all.</param>
internal sealed record ContentCheckSuggestionProblem(string Instruction, RequirementLevel RequirementLevel, string? Guidance = null);
