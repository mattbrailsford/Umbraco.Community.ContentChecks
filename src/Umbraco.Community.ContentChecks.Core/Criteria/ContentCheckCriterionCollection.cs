using Umbraco.Cms.Core.Composing;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// A collection of registered criteria.
/// </summary>
internal sealed class ContentCheckCriterionCollection : BuilderCollectionBase<IContentCheckCriterion>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckCriterionCollection"/> class.
    /// </summary>
    /// <param name="items">A factory function that returns the criterion instances.</param>
    public ContentCheckCriterionCollection(Func<IEnumerable<IContentCheckCriterion>> items)
        : base(items)
    {
    }

    /// <summary>
    /// Gets the criteria that belong to a topic.
    /// </summary>
    /// <param name="topicAlias">The topic check's alias.</param>
    /// <returns>The topic's criteria, in registration order.</returns>
    public IReadOnlyList<IContentCheckCriterion> GetByTopic(string topicAlias)
        => this.Where(c => c.TopicAlias.Equals(topicAlias, StringComparison.OrdinalIgnoreCase)).ToList();
}
