using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Web.Api.Common.Controllers;
using Umbraco.Community.ContentChecks.Web.Api.Common.Routing;
using Umbraco.Community.ContentChecks.Web.Api.Management.Evaluation.Models;
using Umbraco.Community.ContentChecks.Web.Authorization;
using Umbraco.Community.ContentChecks.Web.Runs;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Evaluation.Controllers;

/// <summary>
/// Controller to start a run — one or more content items, checked in the background. A single
/// content key is just the N=1 case of the same mechanism, not a separate endpoint. Section access
/// is checked in the action, not by a policy on the class, because a user without it may start a run
/// for the one document they can update. Every document in the run needs Update, as saving does.
/// </summary>
[ApiVersion("1.0")]
[ApiExplorerSettings(GroupName = Constants.ManagementApi.Feature.Evaluation.GroupName)]
[ContentChecksVersionedManagementApiRoute(Constants.ManagementApi.Feature.Evaluation.RouteSegment)]
public class StartEvaluationController : ContentChecksApiControllerBase
{
    private readonly IContentCheckRunTracker _tracker;
    private readonly IContentCheckRunQueue _queue;
    private readonly IAuthorizationService _authorizationService;
    private readonly IEntityService _entityService;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartEvaluationController"/> class.
    /// </summary>
    /// <param name="tracker">The live-run registry.</param>
    /// <param name="queue">Queues a newly-started run for the background worker.</param>
    /// <param name="authorizationService">Checks who may start the run.</param>
    /// <param name="entityService">Checks the documents exist before the run starts.</param>
    public StartEvaluationController(
        IContentCheckRunTracker tracker,
        IContentCheckRunQueue queue,
        IAuthorizationService authorizationService,
        IEntityService entityService)
    {
        _entityService = entityService;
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
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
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

        if (!await ContentChecksRunAccess.CanStartAsync(_authorizationService, User, requestModel.ContentKeys))
        {
            return Forbid();
        }

        // Authorize first, then look the documents up, as the CMS's own document endpoints do: its
        // permission check lets an unknown key through, so a missing page is a 404 and a real page
        // without Update is a 403, never the other way round. The 403 is in the OpenAPI document
        // already (the CMS adds it for a controller that uses IAuthorizationService), so it is not
        // declared here.
        var distinctKeys = requestModel.ContentKeys.Distinct().ToArray();
        if (_entityService.GetAll(UmbracoObjectTypes.Document, distinctKeys).Count() != distinctKeys.Length)
        {
            return NotFound(CreateProblemDetails(
                "Content not found",
                "One or more of the content items could not be found."));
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
