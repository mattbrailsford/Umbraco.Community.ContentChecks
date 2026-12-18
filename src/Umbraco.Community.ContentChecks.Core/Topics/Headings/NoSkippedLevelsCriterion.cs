using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds a heading that is more than one level below the heading before it, in the content area.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "no-skipped-levels",
    "No skipped levels",
    Description = "Heading levels go down one at a time, such as h2 then h3, never h2 then h4.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class NoSkippedLevelsCriterion : HeadingCriterionBase<object>
{
    /// <inheritdoc />
    protected override string NothingToJudge => "The content area has no headings.";

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> Judged(IReadOnlyList<HeadingItem> items)
        => items.Where(i => !i.IsFake && i.Element.InContentArea).ToList();

    /// <inheritdoc />
    protected override IReadOnlyList<HeadingItem> FindProblems(IReadOnlyList<HeadingItem> judged, object config, ContentCheckCriterionContext context)
    {
        var found = new List<HeadingItem>();
        for (var i = 1; i < judged.Count; i++)
        {
            if (judged[i].Level > judged[i - 1].Level + 1)
            {
                found.Add(judged[i]);
            }
        }

        return found;
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "the heading is more than one level below the one before it.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Change this heading to the level right below the one before it"
            : $"Change these {count} headings to the level right below the one before each";
}
