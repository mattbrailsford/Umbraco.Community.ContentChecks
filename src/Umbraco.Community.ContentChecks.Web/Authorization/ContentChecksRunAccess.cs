using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Who may start or watch a run: Content Checks section access for any run, or, for a run on
/// exactly one document, Browse on that document. Reuses the two policies rather than checking
/// permissions itself.
/// </summary>
internal static class ContentChecksRunAccess
{
    /// <summary>
    /// Whether the user may start or watch a run over the given content keys.
    /// </summary>
    /// <param name="authorizationService">The ASP.NET Core authorization service.</param>
    /// <param name="user">The current backoffice user.</param>
    /// <param name="contentKeys">The run's content keys, or null when they aren't known.</param>
    /// <returns>True when the user may.</returns>
    public static async Task<bool> CanAccessAsync(
        IAuthorizationService authorizationService, ClaimsPrincipal user, IReadOnlyList<Guid>? contentKeys)
    {
        var section = await authorizationService.AuthorizeAsync(
            user, ContentChecksAuthorizationPolicies.SectionAccessContentChecks);
        if (section.Succeeded)
        {
            return true;
        }

        if (contentKeys is not { Count: 1 })
        {
            return false;
        }

        var browse = await authorizationService.AuthorizeAsync(
            user, contentKeys[0], ContentChecksAuthorizationPolicies.DocumentBrowse);
        return browse.Succeeded;
    }
}
