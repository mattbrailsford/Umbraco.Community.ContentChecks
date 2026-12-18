using System.Text.Json;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Checks a policy's check configs against the rules their schemas declare, the same rules that
/// run when a check runs. Each check's own fields are checked, then the settings of each of its
/// enabled criteria (<c>criteria.&lt;alias&gt;.&lt;field&gt;</c>). A check whose alias has no
/// registered type, or that has no stored config yet, is left alone: it takes defaults at run time.
/// </summary>
internal sealed class ContentCheckPolicyValidator
{
    private readonly ContentCheckCollection _checks;
    private readonly ContentCheckCriterionCollection _criteria;
    private readonly IContentCheckConfigSchemaBuilder _schemaBuilder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckPolicyValidator"/> class.
    /// </summary>
    /// <param name="checks">The registered check types.</param>
    /// <param name="criteria">The registered criteria.</param>
    /// <param name="schemaBuilder">Builds a criterion's settings fields, with the same rules the settings screen uses.</param>
    public ContentCheckPolicyValidator(
        ContentCheckCollection checks,
        ContentCheckCriterionCollection criteria,
        IContentCheckConfigSchemaBuilder schemaBuilder)
    {
        _checks = checks;
        _criteria = criteria;
        _schemaBuilder = schemaBuilder;
    }

    /// <summary>
    /// Validates every check in the policy.
    /// </summary>
    /// <param name="policy">The policy about to be saved.</param>
    /// <returns>One readable message per problem; empty when the policy is valid.</returns>
    public IReadOnlyList<string> Validate(ContentCheckPolicy policy)
    {
        var messages = new List<string>();
        foreach (var policyCheck in policy.Checks)
        {
            var check = _checks.GetByAlias(policyCheck.CheckTypeAlias);
            if (check?.ConfigType is not { } configType
                || policyCheck.Config.Config is not { ValueKind: JsonValueKind.Object } config)
            {
                continue;
            }

            var checkName = string.IsNullOrWhiteSpace(policyCheck.Name) ? check.Name : $"{check.Name} ({policyCheck.Name})";

            var schema = check.GetConfigSchema();
            if (schema is not null && Deserialize(configType, config) is { } own)
            {
                messages.AddRange(Describe($"Check '{checkName}'", ContentCheckConfigResolver.CollectErrors(own, schema.Fields)));
            }
            else if (schema is not null)
            {
                messages.Add($"Check '{checkName}': the configuration is not in the expected shape.");
            }

            foreach (var criterion in _criteria.GetByTopic(check.Alias))
            {
                messages.AddRange(ValidateCriterion(checkName, criterion, config));
            }
        }

        return messages;
    }

    private static object? Deserialize(Type type, JsonElement element)
    {
        try
        {
            return element.Deserialize(type, JsonSerializerOptions.Web);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<string> Describe(string subject, IEnumerable<ContentCheckFieldError> errors)
        => errors.Select(e => $"{subject}, field '{e.FieldLabel}' ({e.FieldKey}): {e.Message}");

    private IEnumerable<string> ValidateCriterion(string checkName, IContentCheckCriterion criterion, JsonElement config)
    {
        if (!ContentCheckCriterionBlock.TryGet(config, criterion, out var block, out var enabled) || !enabled)
        {
            return [];
        }

        var subject = $"Check '{checkName}' > criterion '{criterion.Name}'";
        if (Deserialize(criterion.ConfigType, block) is not { } settings)
        {
            return [$"{subject}: the settings are not in the expected shape."];
        }

        // Same field builder as the settings screen's schema, so the rules cannot drift; the key
        // prefix makes the reported key match the screen's dotted key.
        var fields = _schemaBuilder.BuildForType(criterion.ConfigType, criterion.Alias).Fields.ToList();
        foreach (var field in fields)
        {
            field.Key = ContentCheckCriterionBlock.KeyPrefix(criterion.Alias) + field.Key;
        }

        return Describe(subject, ContentCheckConfigResolver.CollectErrors(settings, fields));
    }
}
