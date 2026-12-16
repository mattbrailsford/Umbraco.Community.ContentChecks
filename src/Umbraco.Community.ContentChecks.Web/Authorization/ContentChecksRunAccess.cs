using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Authorization;

/// <summary>
/// Who may start or watch a run. Watching: Content Checks section access for any run, or, for a run
/// on exactly one document, Browse or Update on it, so anyone who can start a run can watch it. Starting: Update on every document in the run (the CMS's
/// rule for saving), and either Content Checks section access or a run on exactly one document.
/// Reuses the policies rather than checking permissions itself.
/// </summary>
internal static class ContentChecksRunAccess
{
    /// <summary>
    /// Whether the user may watch a run over the given content keys.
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
        if (browse.Succeeded)
        {
            return true;
        }

        var update = await authorizationService.AuthorizeAsync(
            user, contentKeys[0], ContentChecksAuthorizationPolicies.DocumentUpdate);
        return update.Succeeded;
    }

    /// <summary>
    /// Whether the user may start a run over the given content keys.
    /// </summary>
    /// <param name="authorizationService">The ASP.NET Core authorization service.</param>
    /// <param name="user">The current backoffice user.</param>
    /// <param name="contentKeys">The run's content keys.</param>
    /// <returns>True when the user may.</returns>
    public static async Task<bool> CanStartAsync(
        IAuthorizationService authorizationService, ClaimsPrincipal user, IReadOnlyList<Guid> contentKeys)
    {
        foreach (var key in contentKeys)
        {
            var update = await authorizationService.AuthorizeAsync(
                user, key, ContentChecksAuthorizationPolicies.DocumentUpdate);
            if (!update.Succeeded)
            {
                return false;
            }
        }

        if (contentKeys.Count == 1)
        {
            return true;
        }

        var section = await authorizationService.AuthorizeAsync(
            user, ContentChecksAuthorizationPolicies.SectionAccessContentChecks);
        return section.Succeeded;
    }
}
