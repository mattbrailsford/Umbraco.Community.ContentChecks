using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Security.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Default handler for <see cref="ContentChecksDocumentBrowseRequirement"/>: Browse permission.
/// </summary>
internal sealed class ContentChecksDocumentBrowseHandler : ContentChecksDocumentPermissionHandler<ContentChecksDocumentBrowseRequirement>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContentChecksDocumentBrowseHandler"/> class.
    /// </summary>
    /// <param name="contentPermissionAuthorizer">The CMS's content permission check.</param>
    /// <param name="authorizationHelper">Resolves the current backoffice user from the principal.</param>
    public ContentChecksDocumentBrowseHandler(
        IContentPermissionAuthorizer contentPermissionAuthorizer, IAuthorizationHelper authorizationHelper)
        : base(contentPermissionAuthorizer, authorizationHelper)
    {
    }

    /// <inheritdoc />
    protected override string ActionLetter => ActionBrowse.ActionLetter;
}
