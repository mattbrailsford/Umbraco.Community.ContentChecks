using Microsoft.AspNetCore.Authorization;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Community.ContentChecks.Core;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Default handler for <see cref="ContentChecksSectionAccessRequirement"/>. Reads the user from the
/// principal being authorized, not the request's security accessor, so it also works inside a
/// SignalR hub method, where that accessor isn't populated.
/// </summary>
internal sealed class ContentChecksSectionAccessHandler : AuthorizationHandler<ContentChecksSectionAccessRequirement>
{
    private readonly IAuthorizationHelper _authorizationHelper;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentChecksSectionAccessHandler"/> class.
    /// </summary>
    /// <param name="authorizationHelper">Resolves the backoffice user from the principal.</param>
    public ContentChecksSectionAccessHandler(IAuthorizationHelper authorizationHelper)
    {
        _authorizationHelper = authorizationHelper;
    }

    /// <inheritdoc />
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ContentChecksSectionAccessRequirement requirement)
    {
        if (_authorizationHelper.TryGetUmbracoUser(context.User, out IUser? currentUser)
            && currentUser.AllowedSections.Contains(ContentChecksConstants.Sections.ContentChecks))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
