using System.Text.Json;
using Umbraco.AI.Core.Tools;
using Umbraco.Community.ContentChecks.Core.Checks;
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
        "the checks it runs, each with its requirement level and, where set, an instruction saying " +
        "what will be asked of you. Use this to learn what will be checked before generating or " +
        "editing content, so you can aim for a pass on the first run_content_checks call rather " +
        "than discovering the checks by failing them. Then the loop is: run run_content_checks " +
        "after every change; to fix an entry, pass its path, culture and segment to " +
        "set_umbraco_content_value (or clear_umbraco_content_value), with the content key as key; fix must-fix items (Mandatory " +
        "checks that Fail) first, then suggestions; the content is ready only when mustFixCount is 0 " +
        "and publishBlocked is false; never publish while blocked; at the round cap, stop and hand " +
        "the rest to a human.";

    /// <summary>
    /// The plain-words instruction a check's config carries, if it has one: a string property named
    /// "instruction" in the config JSON (the rubric check's "Instruction for editors").
    /// </summary>
    /// <param name="config">The check's config.</param>
    /// <returns>The instruction, or <c>null</c> when none is set.</returns>
    internal static string? ReadInstruction(ContentCheckConfig config)
    {
        if (config.Config is not { ValueKind: JsonValueKind.Object } json)
        {
            return null;
        }

        foreach (var property in json.EnumerateObject())
        {
            if (property.Name.Equals("instruction", StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(property.Value.GetString()))
            {
                return property.Value.GetString();
            }
        }

        return null;
    }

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
                        RequirementLevel: check.RequirementLevel.ToString(),
                        Instruction: ReadInstruction(check.Config)))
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
    string RequirementLevel,
    string? Instruction = null);
