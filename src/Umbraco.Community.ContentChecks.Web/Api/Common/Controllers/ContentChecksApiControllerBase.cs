using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Api.Common.Attributes;
using Umbraco.Cms.Api.Common.Builders;
using Umbraco.Cms.Api.Common.Filters;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Web.Common.Filters;

namespace Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;

/// <summary>
/// Base for a Content Checks Management API controller that picks its own access rule on top of
/// backoffice access. Most controllers want <see cref="ContentChecksManagementControllerBase"/>,
/// which adds Content Checks section access.
/// </summary>
/// <remarks>
/// Authorize attributes on a base class can't be relaxed by a derived class, so the section policy
/// lives on the derived base, not here.
/// </remarks>
[ApiController]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[DisableBrowserCache]
[Produces("application/json")]
[MapToApi(Constants.ManagementApi.ApiName)]
[JsonOptionsName(Constants.ManagementApi.ApiName)]
public abstract class ContentChecksApiControllerBase : ControllerBase
{
    /// <summary>
    /// Creates a problem details object with the given title and detail.
    /// </summary>
    /// <param name="title">The title of the problem.</param>
    /// <param name="detail">The detail message of the problem.</param>
    /// <returns>A ProblemDetails object.</returns>
    protected static ProblemDetails CreateProblemDetails(string title, string detail)
        => new ProblemDetailsBuilder()
            .WithTitle(title)
            .WithDetail(detail)
            .Build();
}
