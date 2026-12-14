using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckResults.Controllers;

/// <summary>
/// Controller to get a content item's persisted check results — the last completed run's own
/// output, read without needing a run currently in flight. Returns the same
/// <see cref="ContentCheckAggregateReport"/> shape a live run streams, so the workspace view can
/// render a stored result and a live one identically.
/// </summary>
[ApiVersion("1.0")]
public class ByContentKeyCheckResultsController : CheckResultsControllerBase
{
    private readonly IContentService _contentService;
    private readonly IContentCheckResultService _resultService;
    private readonly IContentCheckResolutionService _resolutionService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ByContentKeyCheckResultsController"/> class.
    /// </summary>
    /// <param name="contentService">Resolves a content item by key.</param>
    /// <param name="resultService">Reads persisted results.</param>
    /// <param name="resolutionService">Resolves each check's current <see cref="RequirementLevel"/>, so an edit to a policy after a check last ran is reflected immediately instead of only after the content is re-checked.</param>
    public ByContentKeyCheckResultsController(
        IContentService contentService,
        IContentCheckResultService resultService,
        IContentCheckResolutionService resolutionService)
    {
        _contentService = contentService;
        _resultService = resultService;
        _resolutionService = resolutionService;
    }

    /// <summary>
    /// Get a content item's persisted check results from its most recently completed run.
    /// </summary>
    /// <param name="contentKey">The content item's key.</param>
    /// <param name="culture">The culture the run was evaluated for.</param>
    /// <param name="segment">The segment the run was evaluated for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The persisted report — empty entries if this item has never been evaluated.</returns>
    [HttpGet($"{{{nameof(contentKey)}}}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentCheckAggregateReport), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByContentKey(
        Guid contentKey, string? culture = null, string? segment = null, CancellationToken cancellationToken = default)
    {
        var content = _contentService.GetById(contentKey);
        if (content is null)
        {
            return ContentNotFound();
        }

        var results = await _resultService.GetByContentKeyAsync(contentKey, culture, segment, cancellationToken);

        // A stored result no longer carries its own RequirementLevel/NotEvaluatedPolicy -- those
        // are resolved live here, the same way the publish gate does it, so a policy edit takes
        // effect immediately rather than only after the content is re-checked. A stored row whose
        // check/path no longer matches any currently-resolved check (e.g. the check was deleted) has
        // nowhere to look up a level for, so it's dropped from the report entirely rather than
        // shown with a nonsense level.
        // Keyed by CheckKey rather than CheckTypeAlias -- two checks can run the same check type at the same
        // location with different config (e.g. two "required property" checks testing different
        // properties), and CheckTypeAlias alone can't tell them apart. Grouped rather than a straight
        // ToDictionary because the same check can still be reached through more than one policy
        // match at the same location (e.g. two policies both carrying the identical check); those
        // collapse safely since they share the same CheckKey and therefore the same RequirementLevel.
        var targets = await _resolutionService.ResolveAsync(content, culture, segment, cancellationToken);
        var levelByLocation = targets
            .SelectMany(target => target.PolicyMatches
                .SelectMany(m => m.Checks)
                .Select(check => (PathKey: PathKey(target.Path), check.CheckKey, check.RequirementLevel)))
            .GroupBy(x => (x.PathKey, x.CheckKey))
            .ToDictionary(g => g.Key, g => g.Max(x => x.RequirementLevel));

        var report = new ContentCheckAggregateReport
        {
            ContentKey = contentKey,
            ContentStamp = results.FirstOrDefault()?.ContentStamp,

            // EF Core round-trips DateTime columns with Kind = Unspecified, so without this the
            // serialized value would be missing its "Z" suffix and a browser would misread it as
            // local time rather than UTC.
            RanAtUtc = results.Count > 0 ? DateTime.SpecifyKind(results.Max(r => r.RanAtUtc), DateTimeKind.Utc) : null,
            Entries = results
                .Where(r => levelByLocation.ContainsKey((PathKey(r.Path), r.CheckKey)))
                .Select(r => new ContentCheckAggregateReportEntry
                {
                    Entry = new ContentCheckReportEntry
                    {
                        CheckTypeAlias = r.CheckTypeAlias,
                        CheckKey = r.CheckKey,
                        RequirementLevel = levelByLocation[(PathKey(r.Path), r.CheckKey)],
                        Result = r.Result,
                    },
                    Path = r.Path,
                }).ToList(),
        };

        return Ok(report);
    }

    /// <summary>
    /// A stable, order-sensitive key for a location path — <see cref="ContentCheckLocationStep"/>
    /// is a plain class with no structural equality of its own. Mirrors
    /// <c>ContentCheckPublishGateService.PathKey</c>, which does the same live-check matching for
    /// the same reason.
    /// </summary>
    private static string PathKey(IReadOnlyList<ContentCheckLocationStep> path) =>
        string.Join('/', path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}"));
}
