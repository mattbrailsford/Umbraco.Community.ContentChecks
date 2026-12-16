using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;
using Umbraco.Community.ContentChecks.Web.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Controllers;

/// <summary>
/// Base controller for the check summary Management API endpoints. Unlike the other Content Checks
/// endpoints these are open to anyone with Browse on the document, not Content Checks section access.
/// </summary>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.CheckSummary.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.CheckSummary.RouteSegment)]
[Authorize(Policy = ContentChecksAuthorizationPolicies.DocumentBrowse)]
public abstract class CheckSummaryControllerBase : ContentChecksApiControllerBase
{
    /// <summary>
    /// Returns a 404 Not Found response for a content item.
    /// </summary>
    /// <returns>A 404 Not Found result.</returns>
    protected IActionResult ContentNotFound() => NotFound(CreateProblemDetails(
        "Content not found",
        "The specified content item could not be found."));
}
