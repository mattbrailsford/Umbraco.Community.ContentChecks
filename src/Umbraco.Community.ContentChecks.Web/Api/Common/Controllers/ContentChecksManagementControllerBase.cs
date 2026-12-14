using Microsoft.AspNetCore.Authorization;
using Umbraco.Community.ContentChecks.Web.Authorization;

namespace Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;

/// <summary>
/// Base controller for every Content Checks Management API controller that is behind Content Checks
/// section access.
/// </summary>
[Authorize(Policy = ContentChecksAuthorizationPolicies.SectionAccessContentChecks)]
public abstract class ContentChecksManagementControllerBase : ContentChecksApiControllerBase
{
}
