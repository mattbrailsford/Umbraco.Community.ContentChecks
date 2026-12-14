using Umbraco.AI.Core.Tools;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Tool that lists every configured content-check policy, so an agent can discover what will be
/// checked before it starts generating or editing content -- without needing arguments, since
/// the full policy list is the point.
/// </summary>
[AITool("list_content_check_policies", "List Content Check Policies", ScopeId = ContentChecksToolScope.ScopeId)]
public sealed class ListContentCheckPoliciesTool : AIToolBase
{
    private readonly IContentCheckPolicyService _policyService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ListContentCheckPoliciesTool"/> class.
    /// </summary>
    /// <param name="policyService">Reads the configured policies.</param>
    public ListContentCheckPoliciesTool(IContentCheckPolicyService policyService)
        => _policyService = policyService;

    /// <inheritdoc />
    public override string Description =>
        "Lists every configured content-check policy -- which content type each applies to, and " +
        "the checks it runs. Use this to learn what will be checked before generating or editing " +
        "content, so you can aim for a pass on the first run_content_checks call rather than " +
        "discovering the checks by failing them.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var policies = await _policyService.GetAllPoliciesAsync(cancellationToken);

        return policies
            .Select(policy => new ContentCheckPolicySummary(
                Key: policy.Key,
                Alias: policy.Alias,
                Name: policy.Name,
                ContentTypeKey: policy.ContentTypeKey,
                Checks: policy.Checks
                    .Select(check => new ContentCheckPolicyCheckSummary(
                        CheckKey: check.Key,
                        CheckTypeAlias: check.CheckTypeAlias,
                        Name: check.Name,
                        RequirementLevel: check.RequirementLevel.ToString()))
                    .ToList()))
            .ToList();
    }
}

/// <summary>
/// One policy, as returned by the list_content_check_policies tool.
/// </summary>
public record ContentCheckPolicySummary(
    Guid Key,
    string Alias,
    string Name,
    Guid ContentTypeKey,
    IReadOnlyList<ContentCheckPolicyCheckSummary> Checks);

/// <summary>
/// One check within a policy, as returned by the list_content_check_policies tool.
/// </summary>
public record ContentCheckPolicyCheckSummary(
    Guid CheckKey,
    string CheckTypeAlias,
    string? Name,
    string RequirementLevel);
