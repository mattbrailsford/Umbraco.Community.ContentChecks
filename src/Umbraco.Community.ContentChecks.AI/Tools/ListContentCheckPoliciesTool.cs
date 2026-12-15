using System.Text.Json;
using Umbraco.AI.Core.Tools;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core;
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
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ContentCheckCollection _checks;
    private readonly IContentTypeService _contentTypeService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ListContentCheckPoliciesTool"/> class.
    /// </summary>
    /// <param name="policyService">Reads the configured policies.</param>
    /// <param name="backOfficeSecurityAccessor">Gives the calling backoffice user, for the section check.</param>
    /// <param name="checks">The registered check types, which state their own default instruction.</param>
    /// <param name="contentTypeService">Reads a policy's content type, for the property names a default instruction uses.</param>
    public ListContentCheckPoliciesTool(
        IContentCheckPolicyService policyService,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ContentCheckCollection checks,
        IContentTypeService contentTypeService)
    {
        _policyService = policyService;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _checks = checks;
        _contentTypeService = contentTypeService;
    }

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

    /// <summary>
    /// The instruction an editor gets when this check fails: the configured one, or for a check that
    /// words a default itself, that default text.
    /// </summary>
    /// <param name="checkType">The check type, or <c>null</c> when its alias isn't registered.</param>
    /// <param name="config">The check's config.</param>
    /// <returns>The instruction, or <c>null</c> when the check words its own at run time.</returns>
    internal static string? InstructionFor(IContentCheck? checkType, ContentCheckConfig config)
        => InstructionFor(checkType, config, _ => null);

    /// <summary>
    /// As <see cref="InstructionFor(IContentCheck?, ContentCheckConfig)"/>, naming properties by their
    /// display name on the content type the policy applies to.
    /// </summary>
    /// <param name="checkType">The check type, or <c>null</c> when its alias isn't registered.</param>
    /// <param name="config">The check's config.</param>
    /// <param name="getPropertyName">Gets a property's display name by alias, or <c>null</c> when unknown.</param>
    /// <returns>The instruction, or <c>null</c> when the check words its own at run time.</returns>
    internal static string? InstructionFor(
        IContentCheck? checkType, ContentCheckConfig config, Func<string, string?> getPropertyName)
        => ReadInstruction(config) ?? checkType?.GetDefaultInstruction(config, getPropertyName);

    /// <summary>
    /// Reads property display names off a content type, including those it inherits from compositions.
    /// </summary>
    /// <param name="contentType">The content type, or <c>null</c> when it no longer exists.</param>
    /// <returns>A lookup by alias that gives <c>null</c> for an unknown property.</returns>
    internal static Func<string, string?> PropertyNamesOf(IContentTypeComposition? contentType)
        => alias => contentType?.CompositionPropertyTypes
            .FirstOrDefault(p => p.Alias.Equals(alias, StringComparison.OrdinalIgnoreCase))?.Name;

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        // Policies hold instructions and config, so they're for users the Content Checks section is
        // open to, the same rule as the policy Management API. No user, no section: refused.
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null || !user.AllowedSections.Contains(ContentChecksConstants.Sections.ContentChecks))
        {
            return new ContentCheckToolRefusal(false, "You don't have access to the content check policies.");
        }

        var policies = await _policyService.GetAllPoliciesAsync(cancellationToken);

        var summaries = new List<ContentCheckPolicySummary>();
        var propertyNamesByContentType = new Dictionary<Guid, Func<string, string?>>();
        foreach (var policy in policies)
        {
            // Several policies often share a content type, so look each one up once per call.
            if (!propertyNamesByContentType.TryGetValue(policy.ContentTypeKey, out var propertyNames))
            {
                propertyNames = PropertyNamesOf(await _contentTypeService.GetAsync(policy.ContentTypeKey));
                propertyNamesByContentType[policy.ContentTypeKey] = propertyNames;
            }

            summaries.Add(new ContentCheckPolicySummary(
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
                        Instruction: InstructionFor(_checks.GetByAlias(check.CheckTypeAlias), check.Config, propertyNames)))
                    .ToList()));
        }

        return summaries;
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
