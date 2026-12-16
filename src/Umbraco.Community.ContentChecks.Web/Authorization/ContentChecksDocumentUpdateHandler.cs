using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Security.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Default handler for <see cref="ContentChecksDocumentUpdateRequirement"/>: Update permission, the
/// same one the CMS asks for when saving a document.
/// </summary>
internal sealed class ContentChecksDocumentUpdateHandler : ContentChecksDocumentPermissionHandler<ContentChecksDocumentUpdateRequirement>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContentChecksDocumentUpdateHandler"/> class.
    /// </summary>
    /// <param name="contentPermissionAuthorizer">The CMS's content permission check.</param>
    /// <param name="authorizationHelper">Resolves the current backoffice user from the principal.</param>
    public ContentChecksDocumentUpdateHandler(
        IContentPermissionAuthorizer contentPermissionAuthorizer, IAuthorizationHelper authorizationHelper)
        : base(contentPermissionAuthorizer, authorizationHelper)
    {
    }

    /// <inheritdoc />
    protected override string ActionLetter => ActionUpdate.ActionLetter;
}
