namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Tells a check what the site is called, so a page title that is only the site name can be found.
/// </summary>
internal interface IContentCheckSiteNameProvider
{
    /// <summary>
    /// Gets the site's name for a page.
    /// </summary>
    /// <param name="contentKey">The key of the page being checked.</param>
    /// <param name="culture">The culture being checked, or <c>null</c> for an invariant check.</param>
    /// <returns>The site name, or <c>null</c> when it can't be worked out.</returns>
    Task<string?> GetSiteNameAsync(Guid contentKey, string? culture);
}
