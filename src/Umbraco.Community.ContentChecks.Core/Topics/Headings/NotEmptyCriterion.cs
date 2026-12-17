using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds headings with no text once whitespace and non-breaking spaces are removed.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "not-empty",
    "Not empty",
    Description = "Every heading has text.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class NotEmptyCriterion : HeadingCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> Judged(IReadOnlyList<HeadingItem> items)
        => items.Where(i => !i.IsFake).ToList();

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> FindProblems(IReadOnlyList<HeadingItem> judged, object config, ContentCheckCriterionContext context)
        => judged.Where(i => i.Text.Length == 0 && !i.HasImage).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "the heading has no text.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1 ? "Add text to this empty heading, or remove it" : $"Add text to these {count} empty headings, or remove them";
}
