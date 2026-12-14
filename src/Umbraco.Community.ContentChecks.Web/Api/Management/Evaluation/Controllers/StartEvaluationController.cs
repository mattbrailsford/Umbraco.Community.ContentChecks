using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;
using Umbraco.Community.ContentChecks.Web.Api.Management.Evaluation.Models;
using Umbraco.Community.ContentChecks.Web.Authorization;
using Umbraco.Community.ContentChecks.Web.Runs;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Evaluation.Controllers;

/// <summary>
/// Controller to start a run — one or more content items, checked in the background. A single
/// content key is just the N=1 case of the same mechanism, not a separate endpoint. Section access
/// is checked in the action, not by a policy on the class, because a Browse-only user may start a
/// run for the one document they can browse.
/// </summary>
[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.Evaluation.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.Evaluation.RouteSegment)]
public class StartEvaluationController : ContentChecksApiControllerBase
{
    private readonly IContentCheckRunTracker _tracker;
    private readonly IContentCheckRunQueue _queue;
    private readonly IAuthorizationService _authorizationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartEvaluationController"/> class.
    /// </summary>
    /// <param name="tracker">The live-run registry.</param>
    /// <param name="queue">Queues a newly-started run for the background worker.</param>
    /// <param name="authorizationService">Checks who may start the run.</param>
    public StartEvaluationController(
        IContentCheckRunTracker tracker, IContentCheckRunQueue queue, IAuthorizationService authorizationService)
    {
        _tracker = tracker;
        _queue = queue;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Start a run against one or more content items. Returns immediately, before any content
    /// has been checked — poll <see cref="GetEvaluationRunController.GetRun"/>, or join the run's
    /// group on <see cref="Runs.ContentCheckRunHub"/> to be pushed progress as it happens.
    /// </summary>
    /// <param name="requestModel">The content items to evaluate.</param>
    /// <returns>The new run's id.</returns>
    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(StartEvaluationResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> StartEvaluation(StartEvaluationRequestModel requestModel)
    {
        if (requestModel.ContentKeys.Count == 0)
        {
            return BadRequest(CreateProblemDetails(
                "No content keys",
                "At least one content key is required."));
        }

        if (requestModel.ContentKeys.Count > Constants.ManagementApi.Feature.Evaluation.MaxBatchSize)
        {
            var detail = $"A single run is capped at {Constants.ManagementApi.Feature.Evaluation.MaxBatchSize} content items.";
            return BadRequest(CreateProblemDetails("Too many content keys", detail));
        }

        if (!await ContentChecksRunAccess.CanAccessAsync(_authorizationService, User, requestModel.ContentKeys))
        {
            return Forbid();
        }

        var run = _tracker.StartRun(requestModel.ContentKeys);
        _queue.Enqueue(run.RunId);

        return CreatedAtAction(
            nameof(GetEvaluationRunController.GetRun),
            nameof(GetEvaluationRunController).Replace("Controller", string.Empty),
            new { runId = run.RunId },
            new StartEvaluationResponseModel { RunId = run.RunId });
    }
}
