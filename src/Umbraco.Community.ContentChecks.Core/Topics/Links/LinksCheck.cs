using HtmlAgilityPack;
using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.Images;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Judges the links of the rendered page, one criterion per kind of problem.
/// </summary>
/// <remarks>
/// Every <c>&lt;a&gt;</c> in the page is collected, including ones without an <c>href</c>: attribution
/// decides whether a finding is the editor's or the template's.
/// </remarks>
[ContentCheck("links", "Link text", Cost = ContentCheckCost.Metered, Kind = ContentCheckKind.Deterministic, Icon = "icon-link")]
internal sealed class LinksCheck : MarkupTopicContentCheckBase<LinkItem, LinksCheckConfig>, IContentCheckRunDependency
{
    private const string ImagesAlias = "images";
    private const string AltPresentAlias = "alt-present";
    private const string LinkedImageAltAlias = "linked-image-alt";

    private readonly ContentCheckCriterionCollection _criteria;
    private readonly IContentCheckConfigResolver _resolver;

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
        _criteria = criteria;
        _resolver = infrastructure.ConfigResolver;
    }

    /// <inheritdoc />
    public override string Description => "Checks that link text says where each link goes, and that links can be followed.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<LinkItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        LinksCheckConfig config,
        CancellationToken cancellationToken)
    {
        var model = await context.GetPageModelAsync().ConfigureAwait(false);

        // An image-only link with no alt is the Images check's to report, but only when that check is
        // in the run with the matching criterion on; otherwise has-text reports the nameless link.
        var altPresentOn = ImagesCriterionIsOn(context.RunChecks, AltPresentAlias);
        var linkedImageAltOn = ImagesCriterionIsOn(context.RunChecks, LinkedImageAltAlias);

        var reportedByImages = altPresentOn || linkedImageAltOn
            ? model.Images
                .Select(image => new ImageItem(image))
                .Where(i => (altPresentOn && AltPresentCriterion.IsProblem(i)) || (linkedImageAltOn && LinkedImageAltCriterion.IsProblem(i)))
                .Select(i => i.Element.Node.Ancestors("a").FirstOrDefault())
                .OfType<HtmlNode>()
                .ToHashSet()
            : [];

        return model.Links.Concat(model.AnchorsWithoutHref)
            .OrderBy(e => e.Position)
            .Select(e => new LinkItem(e, reportedByImages.Contains(e.Node)))
            .ToList();
    }

    /// <inheritdoc />
    public string GetRunDependencyKey(IReadOnlyList<ResolvedContentCheck> runChecks)
        => $"images:{ImagesCriterionIsOn(runChecks, AltPresentAlias)}:{ImagesCriterionIsOn(runChecks, LinkedImageAltAlias)}";

    private bool ImagesCriterionIsOn(IReadOnlyList<ResolvedContentCheck> runChecks, string criterionAlias)
    {
        var criterion = _criteria.GetByTopic(ImagesAlias).FirstOrDefault(c => c.Alias == criterionAlias);
        return criterion is not null
            && runChecks
                .Where(c => c.CheckType.Alias == ImagesAlias)
                .Any(c => _resolver.ResolveCriterion(criterion, c.Config.Config).Enabled);
    }
}
