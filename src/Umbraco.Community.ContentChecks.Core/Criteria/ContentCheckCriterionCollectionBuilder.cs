using Umbraco.Cms.Core.Composing;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// A lazy collection builder for criteria, the same shape as
/// <see cref="Checks.ContentCheckCollectionBuilder"/>.
/// </summary>
internal sealed class ContentCheckCriterionCollectionBuilder
    : LazyCollectionBuilderBase<ContentCheckCriterionCollectionBuilder, ContentCheckCriterionCollection, IContentCheckCriterion>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionCollectionBuilder This => this;
}
