using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Works out which of a page's images, links and headings come from the item's fields.
/// </summary>
internal interface IContentCheckAttributionBuilder
{
    /// <summary>
    /// Builds the attribution of one run's page.
    /// </summary>
    /// <param name="content">The item the page was rendered for.</param>
    /// <param name="culture">The run's culture, or <c>null</c>.</param>
    /// <param name="segment">The run's segment, or <c>null</c>.</param>
    /// <param name="model">The page model.</param>
    /// <param name="pageUrl">The URL the page was fetched from, or <c>null</c>; its host counts as one of the site's own.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The attribution.</returns>
    Task<ContentCheckPageAttribution> BuildAsync(
        IContentCheckSnapshot content,
        string? culture,
        string? segment,
        ContentCheckPageModel model,
        string? pageUrl,
        CancellationToken cancellationToken);
}
