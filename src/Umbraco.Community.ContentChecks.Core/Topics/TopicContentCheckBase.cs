using System.Text.Json;
using Microsoft.Extensions.Logging;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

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
    private const string CriteriaKey = "criteria";
    private const string EnabledKey = "enabled";

    private readonly ContentCheckCriterionCollection _criteria;
    private readonly IContentCheckConfigResolver _resolver;
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TopicContentCheckBase{TItem, TConfig}"/> class.
    /// Creates the topic check.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="logger">Where findings left out for the template are logged.</param>
    protected TopicContentCheckBase(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        ILogger logger)
        : base(infrastructure)
    {
        _criteria = criteria;
        _resolver = infrastructure.ConfigResolver;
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
    /// <returns>The topic's result.</returns>
    protected async Task<ContentCheckResult> RunCriteriaAsync(
        IContentCheckSnapshot content,
        string? culture,
        string? segment,
        ContentCheckConfig config,
        Func<Task<IReadOnlyList<TItem>>> collectItems)
    {
        var enabled = new List<(IContentCheckCriterion Criterion, object Settings)>();
        foreach (var criterion in _criteria.GetByTopic(Alias))
        {
            var (isOn, settings) = ReadCriterionSettings(criterion, config);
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
        var context = new ContentCheckCriterionContext
        {
            ContentKey = content.Key,
            Culture = culture,
            Segment = segment,
        };

        var kept = new List<ContentCheckCriterionResult>();
        var dropped = new List<(string Criterion, string Locator)>();

        foreach (var (criterion, settings) in enabled)
        {
            foreach (var result in criterion.Evaluate(items, settings, context))
            {
                if (result.Fixer == ContentCheckFixer.Template)
                {
                    dropped.AddRange(DescribeDropped(result));
                }
                else
                {
                    kept.Add(result);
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

    private (bool Enabled, object Settings) ReadCriterionSettings(IContentCheckCriterion criterion, ContentCheckConfig config)
    {
        if (config.Config is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty(CriteriaKey, out var criteria)
            && criteria.ValueKind == JsonValueKind.Object
            && criteria.TryGetProperty(criterion.Alias, out var block)
            && block.ValueKind == JsonValueKind.Object)
        {
            var enabled = block.TryGetProperty(EnabledKey, out var flag)
                && (flag.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    ? flag.GetBoolean()
                    : criterion.DefaultOn;

            var settings = _resolver.ResolveModel(criterion.ConfigType, block)
                ?? Activator.CreateInstance(criterion.ConfigType)!;
            return (enabled, settings);
        }

        return (criterion.DefaultOn, Activator.CreateInstance(criterion.ConfigType)!);
    }

    private static ContentCheckResult Merge(IReadOnlyList<ContentCheckCriterionResult> results)
    {
        var worst = results
            .Select(r => r.Status)
            .Where(s => Rank(s) > 0)
            .OrderByDescending(Rank)
            .Cast<ContentCheckStatus?>()
            .FirstOrDefault();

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

    // Fail > Warn > Pass > NotApplicable; anything else (NotEvaluated) doesn't count towards the topic.
    private static int Rank(ContentCheckStatus status) => status switch
    {
        ContentCheckStatus.Fail => 3,
        ContentCheckStatus.Warn => 2,
        ContentCheckStatus.Pass => 1,
        _ => 0,
    };
}
