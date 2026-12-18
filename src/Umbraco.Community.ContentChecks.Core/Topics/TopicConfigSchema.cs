using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics;

/// <summary>
/// Builds a topic check's config schema: the topic's own fields, then each criterion's "On" toggle
/// followed by its settings, keyed <c>criteria.&lt;criterionAlias&gt;.&lt;field&gt;</c>.
/// </summary>
internal static class TopicConfigSchema
{
    private const string DefaultGroup = "#ccFieldGroups_criteriaLabel";

    /// <summary>
    /// Builds the schema.
    /// </summary>
    /// <param name="builder">Builds the topic's own fields.</param>
    /// <param name="configType">The topic's own config type.</param>
    /// <param name="topicAlias">The topic check's alias.</param>
    /// <param name="criteria">The topic's criteria, in the order they are listed.</param>
    /// <returns>The topic's own fields, then the ungrouped criteria, then each named group in the order its first criterion is listed.</returns>
    /// <exception cref="InvalidOperationException">A criterion alias contains a dot, which would split its settings key.</exception>
    public static ContentCheckConfigSchema Build(
        IContentCheckConfigSchemaBuilder builder,
        Type configType,
        string topicAlias,
        IReadOnlyList<IContentCheckCriterion> criteria)
    {
        var own = builder.BuildForType(configType, topicAlias);
        var fields = new List<ContentCheckField>(own.Fields);

        // Group order: ungrouped ("criteria") first, then named groups by first appearance.
        var groups = new List<string> { DefaultGroup };
        foreach (var criterion in criteria)
        {
            if (criterion.Alias.Contains('.'))
            {
                throw new InvalidOperationException(
                    $"The criterion '{criterion.Alias}' of topic '{topicAlias}' has a dot in its alias. Aliases become part of a dotted settings key, so they cannot contain one.");
            }

            var group = GroupOf(criterion);
            if (!groups.Contains(group))
            {
                groups.Add(group);
            }
        }

        var sortOrder = 0;
        foreach (var group in groups)
        {
            foreach (var criterion in criteria.Where(c => GroupOf(c) == group))
            {
                fields.AddRange(ContentCheckConfigSchemaBuilder.BuildCriterionFields(criterion, group, ref sortOrder));
            }
        }

        return new ContentCheckConfigSchema(configType, fields);
    }

    private static string GroupOf(IContentCheckCriterion criterion)
        => string.IsNullOrWhiteSpace(criterion.Group) ? DefaultGroup : ContentCheckConfigSchemaBuilder.ToGroupKey(criterion.Group);
}
