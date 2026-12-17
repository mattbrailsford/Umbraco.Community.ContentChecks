using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds a page with more than one <c>h1</c>. Looks at the whole page. A page with none is
/// <c>has-h1</c>'s to report.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "single-h1",
    "Only one main heading",
    Description = "The page has no more than one main heading (h1).",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class SingleH1Criterion : ContentCheckCriterionBase<HeadingItem, object>
{
    /// <inheritdoc />
    public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<HeadingItem> items, object config, ContentCheckCriterionContext context)
    {
        var h1s = items.Where(i => !i.IsFake && i.Level == 1).ToList();

        return h1s.Count > 1
            ?
            [
                Result(
                    DefaultStatus,
                    $"{h1s.Count} main headings (h1) on the page.",
                    $"Keep one main heading and make the other {h1s.Count - 1} a lower level",
                    h1s.Select(i => new ContentCheckTarget { Element = i.Element.ToTargetElement() }).ToList()),
            ]
            : [Result(ContentCheckStatus.Pass, "The page has no more than one main heading.")];
    }
}
