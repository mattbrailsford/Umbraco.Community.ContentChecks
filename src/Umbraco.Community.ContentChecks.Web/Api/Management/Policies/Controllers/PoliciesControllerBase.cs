using Microsoft.AspNetCore.Mvc;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Policies.Controllers;

/// <summary>
/// Base controller for check policy Management API endpoints.
/// </summary>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.Policies.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.Policies.RouteSegment)]
public abstract class PoliciesControllerBase : ContentChecksManagementControllerBase
{
    /// <summary>
    /// Returns a 404 Not Found response for a policy.
    /// </summary>
    /// <returns>A 404 Not Found result.</returns>
    protected IActionResult PolicyNotFound() => NotFound(CreateProblemDetails(
        "Policy not found",
        "The specified check policy could not be found."));

    /// <summary>
    /// Returns a 400 Bad Request response for an alias already in use by another policy.
    /// </summary>
    /// <param name="detail">The detail message describing the conflict.</param>
    /// <returns>A 400 Bad Request result.</returns>
    protected IActionResult AliasInUse(string detail) => BadRequest(CreateProblemDetails("Alias already in use", detail));

    /// <summary>
    /// Returns a 400 Bad Request response for check settings that break a field rule.
    /// </summary>
    /// <param name="detail">One line per problem, each naming the check and field.</param>
    /// <returns>A 400 Bad Request result.</returns>
    protected IActionResult InvalidCheckSettings(string detail) => BadRequest(CreateProblemDetails("Invalid check settings", detail));
}
