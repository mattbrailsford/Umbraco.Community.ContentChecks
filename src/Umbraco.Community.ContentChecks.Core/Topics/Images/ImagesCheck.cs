using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Judges the alt text of every image on the rendered page, one criterion per kind of problem.
/// </summary>
/// <remarks>
/// Every image in the page is collected, including ones outside the content area: attribution
/// decides whether a finding is the editor's or the template's.
/// </remarks>
[ContentCheck("images", "Images", Cost = ContentCheckCost.Metered, Kind = ContentCheckKind.Deterministic, Icon = "icon-picture")]
internal sealed class ImagesCheck : MarkupTopicContentCheckBase<ImageItem, ImagesCheckConfig>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImagesCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    public ImagesCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ILogger<ImagesCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
    }

    /// <inheritdoc />
    public override string Description => "Checks that images have alt text that describes them well.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<ImageItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        ImagesCheckConfig config,
        CancellationToken cancellationToken)
    {
        var model = await context.GetPageModelAsync().ConfigureAwait(false);
        return model.Images.Select(image => new ImageItem(image)).ToList();
    }
}
