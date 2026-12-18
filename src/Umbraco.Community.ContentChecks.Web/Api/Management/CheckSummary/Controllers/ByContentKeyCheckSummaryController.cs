using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;
using Umbraco.Community.ContentChecks.Web.Authorization;
using Umbraco.Community.ContentChecks.Web.Summary;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Controllers;

/// <summary>
/// Controller to get a content item's check summary: what to fix, what to consider, and how many
/// passed, built from its live checks and last stored results.
/// </summary>
[ApiVersion("1.0")]
public class ByContentKeyCheckSummaryController : CheckSummaryControllerBase
{
    private readonly IContentService _contentService;
    private readonly IContentCheckSummaryBuilder _summaryBuilder;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IUmbracoMapper _umbracoMapper;
    private readonly IAuthorizationService _authorizationService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ByContentKeyCheckSummaryController"/> class.
    /// </summary>
    /// <param name="contentService">Resolves a content item by key.</param>
    /// <param name="summaryBuilder">Builds the summary.</param>
    /// <param name="backOfficeSecurityAccessor">Resolves the current user, for the publish-blocking answer.</param>
    /// <param name="umbracoMapper">Maps the summary to its API response model.</param>
    /// <param name="authorizationService">Says whether the user may start a run on the content item.</param>
    public ByContentKeyCheckSummaryController(
        IContentService contentService,
        IContentCheckSummaryBuilder summaryBuilder,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IUmbracoMapper umbracoMapper,
        IAuthorizationService authorizationService)
    {
        _contentService = contentService;
        _summaryBuilder = summaryBuilder;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _umbracoMapper = umbracoMapper;
        _authorizationService = authorizationService;
    }

    /// <summary>
    /// Get a content item's check summary.
    /// </summary>
    /// <param name="contentKey">The content item's key.</param>
    /// <param name="culture">The culture the run was evaluated for.</param>
    /// <param name="segment">The segment the run was evaluated for.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The summary.</returns>
    [HttpGet($"{{{nameof(contentKey)}}}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(CheckSummaryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByContentKey(
        Guid contentKey, string? culture = null, string? segment = null, CancellationToken cancellationToken = default)
    {
        var content = _contentService.GetById(contentKey);
        if (content is null)
        {
            return ContentNotFound();
        }

        var currentUserKey = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser?.Key;
        var summary = await _summaryBuilder.BuildAsync(content, culture, segment, currentUserKey, cancellationToken);
        var response = _umbracoMapper.Map<CheckSummaryResponseModel>(summary)!;
        response.CanRun = await ContentChecksRunAccess.CanStartAsync(_authorizationService, User, [contentKey]);

        // Suggesting needs the same Update permission as running, so a reader never gets the offer.
        if (!response.CanRun)
        {
            foreach (var place in response.MustFix.Concat(response.Suggestions).SelectMany(row => row.Places))
            {
                place.CanSuggest = false;
            }
        }

        return Ok(response);
    }
}
