using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds a page with no <c>h1</c>. Looks at the whole page.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "has-h1",
    "Has a main heading",
    Description = "The page has a main heading (h1).",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class HasH1Criterion : ContentCheckCriterionBase<HeadingItem, object>
{
    /// <inheritdoc />
    public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<HeadingItem> items, object config, ContentCheckCriterionContext context)
        => items.Any(i => !i.IsFake && i.Level == 1)
            ? [Result(ContentCheckStatus.Pass, "The page has a main heading.")]
            : [Result(DefaultStatus, "The page has no main heading (h1).", "Give the page a main heading")];
}
