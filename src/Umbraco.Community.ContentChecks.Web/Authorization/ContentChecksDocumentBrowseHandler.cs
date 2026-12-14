using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Default handler for <see cref="ContentChecksDocumentBrowseRequirement"/>. Defers the permission
/// check to the CMS's <see cref="IContentPermissionAuthorizer"/>, the same one its document
/// endpoints use.
/// </summary>
internal sealed class ContentChecksDocumentBrowseHandler : AuthorizationHandler<ContentChecksDocumentBrowseRequirement>
{
    /// <summary>The route value holding the document key, as the summary route names it.</summary>
    internal const string ContentKeyRouteValue = "contentKey";

    private readonly IContentPermissionAuthorizer _contentPermissionAuthorizer;
    private readonly IAuthorizationHelper _authorizationHelper;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentChecksDocumentBrowseHandler"/> class.
    /// </summary>
    /// <param name="contentPermissionAuthorizer">The CMS's content permission check.</param>
    /// <param name="authorizationHelper">Resolves the current backoffice user from the principal.</param>
    public ContentChecksDocumentBrowseHandler(
        IContentPermissionAuthorizer contentPermissionAuthorizer, IAuthorizationHelper authorizationHelper)
    {
        _contentPermissionAuthorizer = contentPermissionAuthorizer;
        _authorizationHelper = authorizationHelper;
    }

    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ContentChecksDocumentBrowseRequirement requirement)
    {
        if (context.Resource is not HttpContext httpContext
            || httpContext.Request.RouteValues[ContentKeyRouteValue] is not { } rawKey
            || !Guid.TryParse(rawKey.ToString(), out var contentKey)
            || !_authorizationHelper.TryGetUmbracoUser(context.User, out IUser? user))
        {
            return;
        }

        // The CMS answers "not denied" for a key it can't find, so an unknown document still
        // reaches the controller's own 404 and the 403 never tells a caller whether a key exists.
        if (!await _contentPermissionAuthorizer.IsDeniedAsync(user, contentKey, ActionBrowse.ActionLetter))
        {
            context.Succeed(requirement);
        }
    }
}
