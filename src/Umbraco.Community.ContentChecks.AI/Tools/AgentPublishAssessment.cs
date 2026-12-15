using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Security;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Whether publishing is blocked for the calling backoffice user, and when it can't say, why.
/// </summary>
/// <param name="Blocked"><c>true</c> or <c>false</c>, or <c>null</c> when there is no user to resolve a guard for.</param>
/// <param name="Reason">A line explaining a <c>null</c> answer, or a <c>false</c> one with no guard behind it. <c>null</c> otherwise.</param>
internal sealed record AgentPublishAssessment(bool? Blocked, string? Reason);

/// <summary>
/// Works out whether a run's report blocks publishing for the calling user.
/// </summary>
internal interface IContentCheckAgentPublishAssessor
{
    /// <summary>
    /// Assesses a run's report for the calling user.
    /// </summary>
    /// <param name="content">The checked content.</param>
    /// <param name="report">The run's report.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The assessment.</returns>
    Task<AgentPublishAssessment> AssessAsync(
        IContent content, ContentCheckAggregateReport report, CancellationToken cancellationToken);
}

/// <summary>
/// Works out <see cref="AgentPublishAssessment"/> for a run, the way the publish gate would: a result
/// counts as failing by <see cref="ContentCheckLocations.CountsAsFailing"/>, and the guard resolution
/// the gate uses decides whether that failing level blocks this user. Only ever asks for the calling
/// user, read from the backoffice security context; no tool argument can name another user.
/// </summary>
internal sealed class AgentPublishAssessor : IContentCheckAgentPublishAssessor
{
    private readonly IGuardResolutionService _guardResolutionService;
    private readonly IGuardCoverage _guardCoverage;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    /// <summary>
    /// Initializes a new instance of the <see cref="AgentPublishAssessor"/> class.
    /// </summary>
    /// <param name="guardResolutionService">Resolves whether a failing level blocks the user.</param>
    /// <param name="guardCoverage">Tells whether any guard covers the content.</param>
    /// <param name="backOfficeSecurityAccessor">Reads the calling backoffice user.</param>
    public AgentPublishAssessor(
        IGuardResolutionService guardResolutionService,
        IGuardCoverage guardCoverage,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _guardResolutionService = guardResolutionService;
        _guardCoverage = guardCoverage;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <inheritdoc />
    public async Task<AgentPublishAssessment> AssessAsync(
        IContent content, ContentCheckAggregateReport report, CancellationToken cancellationToken)
    {
        var userKey = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;
        if (userKey is null)
        {
            return new AgentPublishAssessment(
                null,
                "There is no signed-in backoffice user for this call, so it can't say whether publishing is blocked. Ask a human.");
        }

        if (!await _guardCoverage.HasGuardAsync(content, cancellationToken))
        {
            return new AgentPublishAssessment(
                false,
                "No guard covers this content, so no check blocks publishing.");
        }

        var failingLevels = report.Entries
            .Where(e => ContentCheckLocations.CountsAsFailing(e.Entry.Result.Status, e.Entry.NotEvaluatedPolicy))
            .Select(e => e.Entry.RequirementLevel);
        var blocking = await ContentCheckLocations.BlockingLevelsAsync(
            _guardResolutionService, content, failingLevels, userKey, cancellationToken);
        if (blocking.Count > 0)
        {
            return new AgentPublishAssessment(true, null);
        }

        return new AgentPublishAssessment(false, null);
    }
}
