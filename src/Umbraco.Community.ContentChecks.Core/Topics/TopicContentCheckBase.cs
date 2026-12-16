using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics;

/// <summary>
/// Shared engine for a topic check (Images, Links and so on): collects the topic's items once,
/// runs each switched-on criterion over them and merges the criterion results into one check result.
/// </summary>
/// <remarks>
/// Property and markup topics differ only in how they receive their context, so each has a thin base
/// over this one. Criterion results whose fixer resolves to <see cref="ContentCheckFixer.Template"/>
/// are dropped from the result and logged, once per content item per run.
/// </remarks>
/// <typeparam name="TItem">What the topic collects and its criteria judge.</typeparam>
/// <typeparam name="TConfig">The topic's own settings (its criteria's settings are read from the "criteria" block).</typeparam>
internal abstract class TopicContentCheckBase<TItem, TConfig> : ContentCheckMetadataBase<TConfig>
{
    private readonly ContentCheckCriterionCollection _criteria;
    private readonly IContentCheckConfigResolver _resolver;
    private readonly IContentCheckPhraseLists _phraseLists;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TopicContentCheckBase{TItem, TConfig}"/> class.
    /// Creates the topic check.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    protected TopicContentCheckBase(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ILogger logger)
        : base(infrastructure)
    {
        _criteria = criteria;
        _resolver = infrastructure.ConfigResolver;
        _phraseLists = phraseLists;
        _logger = logger;
    }

    /// <summary>
    /// Runs the topic's switched-on criteria over the items and builds the check result.
    /// </summary>
    /// <param name="content">The content being checked.</param>
    /// <param name="culture">The run's culture.</param>
    /// <param name="segment">The run's segment.</param>
    /// <param name="config">The stored check config, holding each criterion's settings.</param>
    /// <param name="collectItems">Collects the topic's items. Called at most once, and not at all when every criterion is off.</param>
    /// <param name="getResultSorter">Optional. Called once after the items are collected; returns a step
    /// that turns each criterion result into the results to keep (a markup topic uses it to sort
    /// findings between the editor and the template).</param>
    /// <returns>The topic's result.</returns>
    protected async Task<ContentCheckResult> RunCriteriaAsync(
        IContentCheckSnapshot content,
        string? culture,
        string? segment,
        ContentCheckConfig config,
        Func<Task<IReadOnlyList<TItem>>> collectItems,
        Func<Task<Func<ContentCheckCriterionResult, IReadOnlyList<ContentCheckCriterionResult>>>>? getResultSorter = null)
    {
        var enabled = new List<(IContentCheckCriterion Criterion, object Settings)>();
        foreach (var criterion in _criteria.GetByTopic(Alias))
        {
            var (isOn, settings) = _resolver.ResolveCriterion(criterion, config.Config);
            if (isOn)
            {
                enabled.Add((criterion, settings));
            }
        }

        if (enabled.Count == 0)
        {
            return Merge([]);
        }

        var items = (await collectItems().ConfigureAwait(false)).Cast<object>().ToList();
        var sort = getResultSorter is null ? null : await getResultSorter().ConfigureAwait(false);
        var context = new ContentCheckCriterionContext
        {
            ContentKey = content.Key,
            Culture = culture,
            Segment = segment,
            PhraseLists = _phraseLists,
        };

        var kept = new List<ContentCheckCriterionResult>();
        var dropped = new List<(string Criterion, string Locator)>();

        foreach (var (criterion, settings) in enabled)
        {
            foreach (var result in criterion.Evaluate(items, settings, context).SelectMany(r => sort?.Invoke(r) ?? [r]))
            {
                var fixer = result.Fixer ?? criterion.Fixer;
                if (fixer == ContentCheckFixer.Template)
                {
                    dropped.AddRange(DescribeDropped(result));
                }
                else
                {
                    kept.Add(result.Fixer == fixer ? result : WithFixer(result, fixer));
                }
            }
        }

        if (dropped.Count > 0)
        {
            _logger.LogInformation(
                "Content check {Topic} left out {Count} finding(s) that belong to the template, not the editor, for content {ContentKey} (culture {Culture}): {Findings}",
                Alias,
                dropped.Count,
                content.Key,
                culture ?? "invariant",
                string.Join("; ", dropped.Select(d => d.Locator.Length == 0 ? d.Criterion : $"{d.Criterion} {d.Locator}")));
        }

        return Merge(kept);
    }

    /// <inheritdoc />
    protected override ContentCheckConfigSchema? BuildConfigSchema()
        => TopicConfigSchema.Build(SchemaBuilder, typeof(TConfig), Alias, _criteria.GetByTopic(Alias));

    private static ContentCheckCriterionResult WithFixer(ContentCheckCriterionResult result, ContentCheckFixer fixer)
        => new()
        {
            Alias = result.Alias,
            Name = result.Name,
            Status = result.Status,
            Message = result.Message,
            Instruction = result.Instruction,
            Fixer = fixer,
            Targets = result.Targets,
        };

    private static IEnumerable<(string Criterion, string Locator)> DescribeDropped(ContentCheckCriterionResult result)
    {
        var locators = result.Targets
            .Select(t => t.Element?.Locator)
            .Where(l => !string.IsNullOrEmpty(l))
            .ToList();

        return locators.Count == 0
            ? [(result.Alias, string.Empty)]
            : locators.Select(l => (result.Alias, l!));
    }

    private static ContentCheckResult Merge(IReadOnlyList<ContentCheckCriterionResult> results)
    {
        var worst = results
            .Select(r => r.Status)
            .Where(s => Rank(s) > 0)
            .OrderByDescending(Rank)
            .Cast<ContentCheckStatus?>()
            .FirstOrDefault();

        if (worst is null && results.Count > 0 && results.All(r => r.Status == ContentCheckStatus.NotEvaluated))
        {
            return new ContentCheckResult
            {
                Status = ContentCheckStatus.NotEvaluated,
                Message = results.Select(r => r.Message).FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
                    ?? "None of the criteria could be evaluated.",
                Criteria = results,
            };
        }

        if (worst is null)
        {
            return new ContentCheckResult
            {
                Status = ContentCheckStatus.NotApplicable,
                Message = "There is nothing to check.",
                Criteria = results,
            };
        }

        var message = worst == ContentCheckStatus.Pass
            ? "Everything checked passed."
            : results.First(r => r.Status == worst).Message;

        return new ContentCheckResult
        {
            Status = worst.Value,
            Message = message,
            Criteria = results,
        };
    }

    // Fail > Warn > Pass > NotApplicable; NotEvaluated doesn't rank, so it only sets the topic's
    // status when every criterion that ran was NotEvaluated.
    private static int Rank(ContentCheckStatus status) => status switch
    {
        ContentCheckStatus.Fail => 3,
        ContentCheckStatus.Warn => 2,
        ContentCheckStatus.Pass => 1,
        _ => 0,
    };
}
