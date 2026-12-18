namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// What a link found in a property value points at.
/// </summary>
internal enum ContentCheckLinkKind
{
    /// <summary>A content item, by key.</summary>
    Document,

    /// <summary>A media item, by key.</summary>
    Media,

    /// <summary>A URL outside the site's content tree.</summary>
    External,
}
