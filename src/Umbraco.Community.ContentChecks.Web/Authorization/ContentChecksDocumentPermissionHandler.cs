using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Base for the handlers that defer a per-document permission check to the CMS's
/// <see cref="IContentPermissionAuthorizer"/>, the same one its document endpoints use. A subclass
/// names the permission (action letter) the requirement stands for.
/// </summary>
/// <typeparam name="TRequirement">The requirement this handler satisfies.</typeparam>
internal abstract class ContentChecksDocumentPermissionHandler<TRequirement> : AuthorizationHandler<TRequirement>
    where TRequirement : IAuthorizationRequirement
{
    /// <summary>The route value holding the document key, as the summary route names it.</summary>
    internal const string ContentKeyRouteValue = "contentKey";

    private readonly IContentPermissionAuthorizer _contentPermissionAuthorizer;
    private readonly IAuthorizationHelper _authorizationHelper;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentChecksDocumentPermissionHandler{TRequirement}"/> class.
    /// </summary>
    /// <param name="contentPermissionAuthorizer">The CMS's content permission check.</param>
    /// <param name="authorizationHelper">Resolves the current backoffice user from the principal.</param>
    protected ContentChecksDocumentPermissionHandler(
        IContentPermissionAuthorizer contentPermissionAuthorizer, IAuthorizationHelper authorizationHelper)
    {
        _contentPermissionAuthorizer = contentPermissionAuthorizer;
        _authorizationHelper = authorizationHelper;
    }

    /// <summary>Gets the action letter of the permission the requirement needs.</summary>
    protected abstract string ActionLetter { get; }

    /// <inheritdoc />
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, TRequirement requirement)
    {
        if (!TryGetContentKey(context.Resource, out var contentKey)
            || !_authorizationHelper.TryGetUmbracoUser(context.User, out IUser? user))
        {
            return;
        }

        // The CMS's check treats a key it can't find as not denied, so an unknown key passes here
        // and reaches the controller's own 404 for every caller, while a real document the caller
        // doesn't have the permission on is a 403.
        if (!await _contentPermissionAuthorizer.IsDeniedAsync(user, contentKey, ActionLetter))
        {
            context.Succeed(requirement);
        }
    }

    // The resource is a document key when a caller checks one directly (a run's key from a request
    // body or the hub), or the request when the key is in the route.
    private static bool TryGetContentKey(object? resource, out Guid contentKey)
    {
        switch (resource)
        {
            case Guid key:
                contentKey = key;
                return true;
            case HttpContext httpContext when httpContext.Request.RouteValues[ContentKeyRouteValue] is { } rawKey:
                return Guid.TryParse(rawKey.ToString(), out contentKey);
            default:
                contentKey = default;
                return false;
        }
    }
}
