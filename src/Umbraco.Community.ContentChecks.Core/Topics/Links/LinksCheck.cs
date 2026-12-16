using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Judges the links of the rendered page, one criterion per kind of problem.
/// </summary>
/// <remarks>
/// Every <c>&lt;a&gt;</c> in the page is collected, including ones without an <c>href</c>: attribution
/// decides whether a finding is the editor's or the template's.
/// </remarks>
[ContentCheck("links", "Links", Cost = ContentCheckCost.Metered, Kind = ContentCheckKind.Deterministic)]
internal sealed class LinksCheck : MarkupTopicContentCheckBase<LinkItem, LinksCheckConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LinksCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    public LinksCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ILogger<LinksCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
    }

    /// <inheritdoc />
    public override string Description => "Checks that links have clear text, lead somewhere and can be followed.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<LinkItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        LinksCheckConfig config,
        CancellationToken cancellationToken)
    {
        var model = await context.GetPageModelAsync().ConfigureAwait(false);
        return model.Links.Concat(model.AnchorsWithoutHref)
            .OrderBy(e => e.Position)
            .Select(e => new LinkItem(e))
            .ToList();
    }
}
