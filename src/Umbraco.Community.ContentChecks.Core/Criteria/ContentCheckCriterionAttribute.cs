using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// Declares a criterion's identity and defaults. Criteria are found through this attribute, the
/// same way check types are found through <see cref="ContentCheckAttribute"/>.
/// </summary>
/// <param name="topicAlias">The alias of the topic check the criterion belongs to.</param>
/// <param name="alias">The criterion's alias, unique within its topic, with no dots.</param>
/// <param name="name">The criterion's display name.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
internal sealed class ContentCheckCriterionAttribute(string topicAlias, string alias, string name) : Attribute
{
    /// <summary>
    /// The alias of the topic check the criterion belongs to.
    /// </summary>
    public string TopicAlias { get; } = topicAlias;

    /// <summary>
    /// The criterion's alias, unique within its topic.
    /// </summary>
    public string Alias { get; } = alias;

    /// <summary>
    /// The criterion's display name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// A one-line description, shown under the criterion's toggle in the settings. Defaults to empty.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// The settings group alias, unique within the topic. Criteria that share a group share a
    /// settings box. <c>null</c> puts the criterion in the default "Criteria" group.
    /// </summary>
    public string? Group { get; set; }

    /// <summary>
    /// Who can fix what the criterion finds. Defaults to <see cref="ContentCheckFixer.Editor"/>.
    /// </summary>
    public ContentCheckFixer Fixer { get; set; } = ContentCheckFixer.Editor;

    /// <summary>
    /// The status reported when the criterion finds a problem. Defaults to <see cref="ContentCheckStatus.Warn"/>.
    /// </summary>
    public ContentCheckStatus DefaultStatus { get; set; } = ContentCheckStatus.Warn;

    /// <summary>
    /// Whether the criterion is switched on by default. Defaults to <c>true</c>.
    /// </summary>
    public bool DefaultOn { get; set; } = true;
}
