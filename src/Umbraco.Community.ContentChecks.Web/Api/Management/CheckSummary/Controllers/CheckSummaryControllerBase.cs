using Microsoft.AspNetCore.Mvc;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Controllers;

/// <summary>
/// Base controller for the check summary Management API endpoints.
/// </summary>
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.CheckSummary.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.CheckSummary.RouteSegment)]
public abstract class CheckSummaryControllerBase : ContentChecksManagementControllerBase
{
    /// <summary>
    /// Returns a 404 Not Found response for a content item.
    /// </summary>
    /// <returns>A 404 Not Found result.</returns>
    protected IActionResult ContentNotFound() => NotFound(CreateProblemDetails(
        "Content not found",
        "The specified content item could not be found."));
}
