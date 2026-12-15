using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Web.Runs;

/// <summary>
/// Evaluates one content item for a background run and stores what came out. A culture-variant page
/// is evaluated once per culture and each set stored under that culture, so the Checks tab and the
/// publish gate, which read by culture, find them. An invariant page is evaluated once with no
/// culture and stored under none. Progress is reported for the whole item across its cultures,
/// assuming each later culture has as many targets as the one running.
/// </summary>
internal sealed class ContentCheckItemEvaluator
{
    private readonly IContentCheckEvaluationService _evaluationService;
    private readonly IContentCheckResultService _resultService;
    private readonly ILanguageService _languageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckItemEvaluator"/> class.
    /// </summary>
    /// <param name="evaluationService">Evaluates the item.</param>
    /// <param name="resultService">Stores each evaluation's results.</param>
    /// <param name="languageService">Gives the default language.</param>
    public ContentCheckItemEvaluator(
        IContentCheckEvaluationService evaluationService,
        IContentCheckResultService resultService,
        ILanguageService languageService)
    {
        _evaluationService = evaluationService;
        _resultService = resultService;
        _languageService = languageService;
    }

    /// <summary>
    /// Evaluates the item and stores the results, replacing the previous ones only once an
    /// evaluation has fully succeeded -- a run that fails partway through never wipes out a
    /// previous good run's results.
    /// </summary>
    /// <param name="content">The content item.</param>
    /// <param name="progress">Optional progress callback.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The report to show for the item: the default culture's, or the only one.</returns>
    public async Task<ContentCheckAggregateReport> EvaluateAndStoreAsync(
        IContent content, IProgress<ContentCheckEvaluationProgress>? progress, CancellationToken cancellationToken)
    {
        var defaultCulture = await _languageService.GetDefaultIsoCodeAsync();
        ContentCheckAggregateReport? shown = null;

        var cultures = CulturesToEvaluate(content, defaultCulture);
        var targetsDone = 0;
        for (var index = 0; index < cultures.Count; index++)
        {
            var culture = cultures[index];
            var cultureTotal = 0;
            var offset = targetsDone;
            var remaining = cultures.Count - index - 1;
            var cultureProgress = progress is null
                ? null
                : new SynchronousProgress(p =>
                {
                    cultureTotal = p.TargetsTotal;

                    // A culture with no targets can't size the cultures still to run, and reporting
                    // it would make the estimate read "N of N" before the last culture has run.
                    if (p.TargetsTotal == 0 && remaining > 0)
                    {
                        return;
                    }

                    progress.Report(new ContentCheckEvaluationProgress
                    {
                        TargetsCompleted = offset + p.TargetsCompleted,
                        TargetsTotal = offset + p.TargetsTotal + (remaining * p.TargetsTotal),
                    });
                });
            var report = await _evaluationService.EvaluateAsync(content, culture, progress: cultureProgress, cancellationToken: cancellationToken);
            targetsDone += cultureTotal;
            if (shown is null || string.Equals(culture, defaultCulture, StringComparison.OrdinalIgnoreCase))
            {
                shown = report;
            }

            var ranAtUtc = DateTime.UtcNow;
            var storedResults = report.Entries.Select(entry => new ContentCheckStoredResult
            {
                ContentKey = content.Key,
                ContentStamp = report.ContentStamp,
                Culture = culture,
                Path = entry.Path,
                CheckTypeAlias = entry.Entry.CheckTypeAlias,
                CheckKey = entry.Entry.CheckKey,
                Result = entry.Entry.Result,
                RanAtUtc = ranAtUtc,
            }).ToList();
            await _resultService.ReplaceForContentAsync(content.Key, culture, segment: null, storedResults, cancellationToken);
        }

        return shown!;
    }

    // Unlike Progress<T>, runs the callback inline, so the culture's total is known when its evaluation ends.
    private sealed class SynchronousProgress(Action<ContentCheckEvaluationProgress> report) : IProgress<ContentCheckEvaluationProgress>
    {
        public void Report(ContentCheckEvaluationProgress value) => report(value);
    }

    private static IReadOnlyList<string?> CulturesToEvaluate(IContent content, string defaultCulture)
    {
        if (!content.ContentType.VariesByCulture())
        {
            return [null];
        }

        var cultures = content.AvailableCultures.Cast<string?>().ToList();
        return cultures.Count > 0 ? cultures : [defaultCulture];
    }
}
