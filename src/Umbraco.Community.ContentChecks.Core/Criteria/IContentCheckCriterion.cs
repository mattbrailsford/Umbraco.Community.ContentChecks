using Umbraco.Cms.Core.Composing;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// One judgement a topic check makes about the items it collected, such as "Alt text present" for
/// the Images topic. A criterion receives the topic's items, its own settings and a context, and
/// returns criterion results. It never fetches, parses or reads content.
/// </summary>
/// <remarks>
/// Internal until two or three topics have shipped, so the shape can still change. Implement it
/// by inheriting <see cref="ContentCheckCriterionBase{TItem, TConfig}"/> and marking the class
/// with <see cref="ContentCheckCriterionAttribute"/>.
/// </remarks>
internal interface IContentCheckCriterion : IDiscoverable
{
    /// <summary>
    /// The criterion's alias, unique within its topic, such as <c>alt-present</c>. Never contains
    /// a dot, because it becomes part of a dotted settings key.
    /// </summary>
    string Alias { get; }

    /// <summary>
    /// The criterion's display name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// A one-line description of what the criterion checks, shown under its toggle in the settings.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// The alias of the topic check this criterion belongs to.
    /// </summary>
    string TopicAlias { get; }

    /// <summary>
    /// The settings group the criterion's fields sit in, or <c>null</c> for the default
    /// "Criteria" group.
    /// </summary>
    string? Group { get; }

    /// <summary>
    /// Who can fix what this criterion finds, unless a result says otherwise.
    /// </summary>
    ContentCheckFixer Fixer { get; }

    /// <summary>
    /// The status the criterion reports when it finds a problem, unless settings change it.
    /// </summary>
    ContentCheckStatus DefaultStatus { get; }

    /// <summary>
    /// Whether the criterion is switched on until a policy says otherwise.
    /// </summary>
    bool DefaultOn { get; }

    /// <summary>
    /// The type of the criterion's settings.
    /// </summary>
    Type ConfigType { get; }

    /// <summary>
    /// The type of the items the criterion judges.
    /// </summary>
    Type ItemType { get; }

    /// <summary>
    /// Judges the topic's items.
    /// </summary>
    /// <param name="items">The items the topic collected. Each is an instance of <see cref="ItemType"/>.</param>
    /// <param name="config">The criterion's settings, an instance of <see cref="ConfigType"/>.</param>
    /// <param name="context">What the criterion needs to know about the content being checked.</param>
    /// <returns>The criterion results, empty when there is nothing to report.</returns>
    IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<object> items,
        object config,
        ContentCheckCriterionContext context);
}
