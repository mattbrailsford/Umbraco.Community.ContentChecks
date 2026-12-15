namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Authorization policy names for the Content Checks Management API.
/// </summary>
public static class ContentChecksAuthorizationPolicies
{
    /// <summary>
    /// Requires the current backoffice user to have access to Content Checks' own top-level
    /// section (<see cref="Core.ContentChecksConstants.Sections.ContentChecks"/>) — a dedicated section, not
    /// Settings, so a content-editor user group can be granted exactly this and nothing else.
    /// </summary>
    public const string SectionAccessContentChecks = nameof(SectionAccessContentChecks);

    /// <summary>
    /// Requires the current backoffice user to also have access to Umbraco's own built-in
    /// Settings section — gates the Guards authoring surface, a
    /// site-configuration concern layered on top of section access, not a replacement for it.
    /// </summary>
    public const string SectionAccessSettings = nameof(SectionAccessSettings);

    /// <summary>
    /// Requires the current backoffice user to have Browse permission on the document whose key is
    /// in the route's <c>contentKey</c> value, with no Content Checks section access needed.
    /// </summary>
    public const string DocumentBrowse = nameof(DocumentBrowse);

    /// <summary>
    /// Requires the current backoffice user to have Update permission on the document whose key is
    /// the resource: the permission needed to start a run on it.
    /// </summary>
    public const string DocumentUpdate = nameof(DocumentUpdate);
}
