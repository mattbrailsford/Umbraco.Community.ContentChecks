using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// One open (Warn or Fail) finding of a check result, with the places it points at.
/// </summary>
/// <param name="Instruction">What to do about it.</param>
/// <param name="CriterionAlias">The criterion that failed, or null when the check has no criteria.</param>
/// <param name="Places">Each target with the blocks it sits in.</param>
/// <param name="Guidance">What the check requires, in its own words, or null.</param>
internal sealed record ContentCheckOpenFinding(
    string Instruction,
    string? CriterionAlias,
    IReadOnlyList<(IReadOnlyList<ContentCheckLocationStep> Path, ContentCheckTarget Target)> Places,
    string? Guidance = null);

/// <summary>
/// The one rule for reading a result's open findings that name a field. A result with criteria is one
/// finding per criterion that is open; one without is a single finding. A criterion's target may name
/// its own block path.
/// </summary>
internal static class ContentCheckOpenFindings
{
    /// <summary>
    /// Reads the open findings of one result.
    /// </summary>
    /// <param name="resultPath">The blocks the check resolved in.</param>
    /// <param name="checkTypeAlias">The check type's alias.</param>
    /// <param name="checkName">The check's own name, or null.</param>
    /// <param name="checkTypeName">The check type's name, or null.</param>
    /// <param name="result">The result.</param>
    /// <returns>The open findings.</returns>
    public static IEnumerable<ContentCheckOpenFinding> Of(
        IReadOnlyList<ContentCheckLocationStep> resultPath,
        string checkTypeAlias,
        string? checkName,
        string? checkTypeName,
        ContentCheckResult result)
    {
        if (result.Criteria is { } criteria)
        {
            foreach (var criterion in criteria.Where(c => ContentCheckLocations.IsOpen(c.Status)))
            {
                yield return new ContentCheckOpenFinding(
                    FirstNonBlank(criterion.Instruction, criterion.Name, criterion.Alias)!,
                    criterion.Alias,
                    criterion.Targets.Select(t => (t.Path ?? resultPath, t)).ToList());
            }

            yield break;
        }

        if (ContentCheckLocations.IsOpen(result.Status))
        {
            yield return new ContentCheckOpenFinding(
                FirstNonBlank(result.Instruction, checkName, checkTypeName, checkTypeAlias)!,
                null,
                (result.Targets ?? []).Select(t => (resultPath, t)).ToList(),
                string.IsNullOrWhiteSpace(result.Guidance) ? null : result.Guidance);
        }
    }

    private static string? FirstNonBlank(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
}
