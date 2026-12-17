using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics;

/// <summary>
/// A topic check that reads the rendered page, like <see cref="MarkupContentCheckBase{TConfig}"/>.
/// A page that can't be fetched gives <see cref="ContentCheckStatus.NotEvaluated"/>.
/// </summary>
/// <typeparam name="TItem">What the topic collects.</typeparam>
/// <typeparam name="TConfig">The topic's own settings.</typeparam>
internal abstract class MarkupTopicContentCheckBase<TItem, TConfig> : TopicContentCheckBase<TItem, TConfig>, IMarkupContentCheck
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MarkupTopicContentCheckBase{TItem, TConfig}"/> class.
    /// Creates the topic check.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    protected MarkupTopicContentCheckBase(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ILogger logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
    }

    /// <inheritdoc />
    public Task<ContentCheckResult> EvaluateAsync(
        ContentCheckMarkupContext context,
        ContentCheckConfig config,
        CancellationToken cancellationToken)
    {
        if (!context.Markup.Success)
        {
            return Task.FromResult(new ContentCheckResult
            {
                Status = ContentCheckStatus.NotEvaluated,
                Message = context.Markup.FailureMessage,
                NotEvaluatedReason = ContentCheckNotEvaluatedReason.Error,
            });
        }

        var topicConfig = ResolveConfig(config) ?? CreateDefaultConfig();
        return RunCriteriaAsync(
            context.Content,
            context.Culture,
            context.Segment,
            config,
            () => CollectItemsAsync(context, topicConfig, cancellationToken),
            async () =>
            {
                var page = await context.GetAttributionAsync().ConfigureAwait(false);
                return r => ContentCheckAttributionSorter.Sort(page, r);
            });
    }

    /// <summary>
    /// Collects the items this topic's criteria judge, once per run.
    /// </summary>
    /// <param name="context">The page and content being checked.</param>
    /// <param name="config">The topic's own settings.</param>
    /// <param name="cancellationToken">Cancels the run.</param>
    /// <returns>The items.</returns>
    protected abstract Task<IReadOnlyList<TItem>> CollectItemsAsync(
        ContentCheckMarkupContext context,
        TConfig config,
        CancellationToken cancellationToken);
}
