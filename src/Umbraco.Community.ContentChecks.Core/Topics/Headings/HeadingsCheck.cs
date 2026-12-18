using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Judges the heading structure of the rendered page, one criterion per kind of problem.
/// </summary>
/// <remarks>
/// Collects every heading on the page plus bold-only paragraphs. Each criterion picks the part it
/// judges: <c>has-h1</c> and <c>single-h1</c> the whole page, the others the content area.
/// </remarks>
[ContentCheck("headings", "Headings", Cost = ContentCheckCost.Metered, Kind = ContentCheckKind.Deterministic, Icon = "icon-heading")]
internal sealed class HeadingsCheck : MarkupTopicContentCheckBase<HeadingItem, HeadingsCheckConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="HeadingsCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    public HeadingsCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ILogger<HeadingsCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
    }

    /// <inheritdoc />
    public override string Description => "Checks that the page's headings give it a clear outline.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<HeadingItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        HeadingsCheckConfig config,
        CancellationToken cancellationToken)
    {
        var model = await context.GetPageModelAsync().ConfigureAwait(false);
        return model.Headings.Select(h => new HeadingItem(h, isFake: false))
            .Concat(model.BoldParagraphs.Select(p => new HeadingItem(p, isFake: true)))
            .OrderBy(i => i.Element.Position)
            .ToList();
    }
}
