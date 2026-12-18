namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// One link found in a property value: a content or media key, or an external URL.
/// </summary>
/// <param name="Kind">What the link points at.</param>
/// <param name="Key">The content or media key; <c>null</c> for an external link.</param>
/// <param name="Url">The URL; <c>null</c> for a content or media link.</param>
internal sealed record ContentCheckLinkReference(ContentCheckLinkKind Kind, Guid? Key, string? Url)
{
    /// <summary>
    /// Creates a reference to a content item.
    /// </summary>
    /// <param name="key">The content key.</param>
    /// <returns>The reference.</returns>
    public static ContentCheckLinkReference ForDocument(Guid key) => new(ContentCheckLinkKind.Document, key, null);

    /// <summary>
    /// Creates a reference to a media item.
    /// </summary>
    /// <param name="key">The media key.</param>
    /// <returns>The reference.</returns>
    public static ContentCheckLinkReference ForMedia(Guid key) => new(ContentCheckLinkKind.Media, key, null);

    /// <summary>
    /// Creates a reference to an external URL.
    /// </summary>
    /// <param name="url">The URL.</param>
    /// <returns>The reference.</returns>
    public static ContentCheckLinkReference ForExternal(string url) => new(ContentCheckLinkKind.External, null, url);
}
