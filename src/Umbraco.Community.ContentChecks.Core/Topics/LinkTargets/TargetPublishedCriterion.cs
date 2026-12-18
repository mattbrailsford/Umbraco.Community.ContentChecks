using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// Finds links to a page that is not published in the run's culture. A page scheduled to publish counts as published.
/// </summary>
[ContentCheckCriterion(
    "link-targets",
    "target-published",
    "Target published",
    Description = "Every linked page is published, or scheduled to be, in this language.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class TargetPublishedCriterion : LinkTargetCriterionBase
{
    /// <inheritdoc />
    protected override LinkTargetState ProblemState => LinkTargetState.Unpublished;

    /// <inheritdoc />
    protected override string Describe(object config) => "are pages that are not published.";

    /// <inheritdoc />
    /// <remarks>Media has no published state, and a missing or trashed page is another criterion's finding.</remarks>
    protected override IReadOnlyList<LinkTargetItem> Judged(IReadOnlyList<LinkTargetItem> items)
        => items
            .Where(i => i.Kind == ContentCheckLinkKind.Document && i.State is LinkTargetState.Fine or LinkTargetState.Unpublished)
            .ToList();

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Publish the page this links to, or link to another page"
            : $"Publish the {count} pages these link to, or link to other pages";
}
