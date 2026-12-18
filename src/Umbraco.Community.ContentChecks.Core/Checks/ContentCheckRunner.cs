using System.Diagnostics;
using HtmlAgilityPack;
using Umbraco.Cms.Core.Events;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Default implementation of <see cref="IContentCheckRunner"/>.
/// </summary>
/// <remarks>
/// Ordering keys off <see cref="ContentCheckCost"/>, not <see cref="ContentCheckKind"/> — whether
/// a check's output is reproducible is a cache/disclosure concern; whether it's cheap to run is
/// what scheduling actually needs:
/// <list type="number">
/// <item>Every <c>Free</c> check runs first, always.</item>
/// <item>If any <c>Free</c> check at <see cref="RequirementLevel.Mandatory"/> produced <see cref="ContentCheckStatus.Fail"/>,
/// every <c>Metered</c> check short-circuits straight to <see cref="ContentCheckNotEvaluatedReason.ShortCircuited"/>
/// — no expensive call is made. This is a cost decision, not an enforcement one: a run never
/// resolves who a failure blocks, so it short-circuits on how important a
/// failing check is declared to be, not on whether it would go on to block anyone.</item>
/// <item>Otherwise every <c>Metered</c> check runs, concurrently, up to a per-run cap.</item>
/// </list>
/// </remarks>
internal sealed class ContentCheckRunner : IContentCheckRunner
{
    private const int MaxConcurrentMeteredChecks = 4;

    private readonly IContentCheckResultCache _cache;
    private readonly IEventAggregator _eventAggregator;
    private readonly IContentCheckMarkupProvider _markupProvider;
    private readonly IContentCheckAttributionBuilder _attributionBuilder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckRunner"/> class.
    /// </summary>
    /// <param name="cache">The result cache.</param>
    /// <param name="eventAggregator">Publishes <see cref="ContentCheckReportCompletedNotification"/> after each run.</param>
    /// <param name="markupProvider">Fetches markup for any <see cref="IMarkupContentCheck"/> check.</param>
    /// <param name="attributionBuilder">Works out which page elements come from the item's fields.</param>
    public ContentCheckRunner(
        IContentCheckResultCache cache,
        IEventAggregator eventAggregator,
        IContentCheckMarkupProvider markupProvider,
        IContentCheckAttributionBuilder attributionBuilder)
    {
        _attributionBuilder = attributionBuilder;
        _cache = cache;
        _eventAggregator = eventAggregator;
        _markupProvider = markupProvider;
    }

    /// <inheritdoc />
    public async Task<ContentCheckReport> RunAsync(ContentCheckRunRequest request, CancellationToken cancellationToken)
    {
        var freeChecks = request.Checks.Where(r => r.CheckType.Cost == ContentCheckCost.Free).ToList();
        var meteredChecks = request.Checks.Where(r => r.CheckType.Cost == ContentCheckCost.Metered).ToList();

        // Fetched at most once per run, lazily -- only triggered the first time a check that's
        // actually an IMarkupContentCheck runs (never eagerly here), and shared by every markup
        // check in this run via Lazy<Task<T>>'s own thread-safe caching. A page with no markup
        // checks never fetches at all; a markup check skipped by the mandatory-Free-failure
        // short-circuit below never triggers it either.
        var markupFetch = request.Checks.Any(r => r.CheckType is IMarkupContentCheck)
            ? new Lazy<Task<ContentCheckMarkupResult>>(() => _markupProvider.GetMarkupAsync(
                new ContentCheckMarkupRequest
                {
                    ContentKey = request.Content.Key,
                    Culture = request.Culture,
                    Segment = request.Segment,
                },
                cancellationToken))
            : null;

        // Parsed at most once per run too, the same "share it, don't refetch/reparse it" idea one
        // level up from markupFetch above -- two structural markup checks in the same run share
        // one HtmlDocument instead of each parsing the same HTML independently. Built from
        // markupFetch, not the eventual Html string directly, since the fetch itself is still
        // lazy at this point; only actually parses once a markup check's own EvaluateAsync
        // touches ContentCheckMarkupContext.GetDocumentAsync().
        var markupDocument = markupFetch is null
            ? null
            : new Lazy<Task<HtmlDocument>>(async () =>
            {
                var markup = await markupFetch.Value;
                var document = new HtmlDocument();
                document.LoadHtml(markup.Html ?? string.Empty);
                return document;
            });

        // One page model per run too, built from the shared document on first use.
        var markupPageModel = markupDocument is null
            ? null
            : ContentCheckMarkupContext.CreatePageModel(markupDocument);

        // And one attribution, built from the page model on first use.
        var markupAttribution = markupPageModel is null
            ? null
            : new Lazy<Task<ContentCheckPageAttribution>>(async () =>
                await _attributionBuilder.BuildAsync(
                    request.Content, request.Culture, request.Segment, await markupPageModel.Value, (await markupFetch!.Value).Url, cancellationToken));

        var entries = new List<ContentCheckReportEntry>(request.Checks.Count);

        foreach (var check in freeChecks)
        {
            entries.Add(await RunCheckAsync(check, request, markupFetch, markupDocument, markupPageModel, markupAttribution, cancellationToken));
        }

        var mandatoryFreeFailure = entries.Any(e =>
            e.RequirementLevel == RequirementLevel.Mandatory && e.Result.Status == ContentCheckStatus.Fail);

        if (mandatoryFreeFailure)
        {
            entries.AddRange(meteredChecks.Select(check => new ContentCheckReportEntry
            {
                CheckKey = check.CheckKey,
                CheckTypeAlias = check.CheckType.Alias,
                RequirementLevel = check.RequirementLevel,
                NotEvaluatedPolicy = check.NotEvaluatedPolicy,
                Result = new ContentCheckResult
                {
                    Status = ContentCheckStatus.NotEvaluated,
                    Message = "Skipped: a blocking check already failed.",
                    NotEvaluatedReason = ContentCheckNotEvaluatedReason.ShortCircuited,
                },
            }));
        }
        else if (meteredChecks.Count > 0)
        {
            using var throttle = new SemaphoreSlim(MaxConcurrentMeteredChecks);
            var meteredEntries = await Task.WhenAll(meteredChecks.Select(check =>
                RunThrottledCheckAsync(check, request, markupFetch, markupDocument, markupPageModel, markupAttribution, throttle, cancellationToken)));
            entries.AddRange(meteredEntries);
        }

        var report = new ContentCheckReport { Entries = entries };

        // A trial run (a value re-checked in memory) must leave no trace, so nothing listens to it.
        if (!request.IsTrial)
        {
            await _eventAggregator.PublishAsync(
                new ContentCheckReportCompletedNotification
                {
                    Report = report,
                    ContentKey = request.Content.Key,
                    ContentTypeAlias = request.Content.ContentTypeAlias,
                    Culture = request.Culture,
                    Segment = request.Segment,
                },
                cancellationToken);
        }

        return report;
    }

    private async Task<ContentCheckReportEntry> RunThrottledCheckAsync(
        ResolvedContentCheck check,
        ContentCheckRunRequest request,
        Lazy<Task<ContentCheckMarkupResult>>? markupFetch,
        Lazy<Task<HtmlDocument>>? markupDocument,
        Lazy<Task<ContentCheckPageModel>>? markupPageModel,
        Lazy<Task<ContentCheckPageAttribution>>? markupAttribution,
        SemaphoreSlim throttle,
        CancellationToken cancellationToken)
    {
        await throttle.WaitAsync(cancellationToken);
        try
        {
            return await RunCheckAsync(check, request, markupFetch, markupDocument, markupPageModel, markupAttribution, cancellationToken);
        }
        finally
        {
            throttle.Release();
        }
    }

    private async Task<ContentCheckReportEntry> RunCheckAsync(
        ResolvedContentCheck check,
        ContentCheckRunRequest request,
        Lazy<Task<ContentCheckMarkupResult>>? markupFetch,
        Lazy<Task<HtmlDocument>>? markupDocument,
        Lazy<Task<ContentCheckPageModel>>? markupPageModel,
        Lazy<Task<ContentCheckPageAttribution>>? markupAttribution,
        CancellationToken cancellationToken)
    {
        var cacheKey = BuildCacheKey(check, request);

        if (cacheKey is not null)
        {
            var cached = await _cache.GetAsync(cacheKey, cancellationToken);
            if (cached is not null)
            {
                return new ContentCheckReportEntry
                {
                    CheckKey = check.CheckKey,
                    CheckTypeAlias = check.CheckType.Alias,
                    RequirementLevel = check.RequirementLevel,
                    NotEvaluatedPolicy = check.NotEvaluatedPolicy,
                    Result = cached,
                    Elapsed = TimeSpan.Zero,
                };
            }
        }

        var stopwatch = Stopwatch.StartNew();
        ContentCheckResult result;
        try
        {
            result = check.CheckType switch
            {
                IMarkupContentCheck markupCheck => await markupCheck.EvaluateAsync(
                    new ContentCheckMarkupContext
                    {
                        Content = request.Content,
                        Culture = request.Culture,
                        Segment = request.Segment,
                        Markup = await markupFetch!.Value,
                        Document = markupDocument!,
                        PageModel = markupPageModel,
                        Attribution = markupAttribution,
                        RunChecks = request.Checks,
                    },
                    check.Config,
                    cancellationToken),
                IPropertyContentCheck propertyCheck => await propertyCheck.EvaluateAsync(
                    new ContentCheckContext
                    {
                        Content = request.Content,
                        Culture = request.Culture,
                        Segment = request.Segment,
                    },
                    check.Config,
                    cancellationToken),
                _ => throw new InvalidOperationException(
                    $"Check '{check.CheckType.Alias}' is neither an {nameof(IPropertyContentCheck)} nor an {nameof(IMarkupContentCheck)}."),
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result = new ContentCheckResult
            {
                Status = ContentCheckStatus.NotEvaluated,
                Message = $"The check threw: {ex.Message}",
                NotEvaluatedReason = ContentCheckNotEvaluatedReason.Error,
            };
        }

        stopwatch.Stop();

        if (cacheKey is not null)
        {
            await _cache.SetAsync(cacheKey, result, cancellationToken);
        }

        return new ContentCheckReportEntry
        {
            CheckKey = check.CheckKey,
            CheckTypeAlias = check.CheckType.Alias,
            RequirementLevel = check.RequirementLevel,
            NotEvaluatedPolicy = check.NotEvaluatedPolicy,
            Result = result,
            Elapsed = stopwatch.Elapsed,
        };
    }

    /// <summary>
    /// Builds the cache key for one check against one snapshot, or <c>null</c> if the snapshot can't
    /// say when its content last changed — in which case it isn't cached at all, rather than being
    /// cached against something that doesn't actually track change.
    /// <para>
    /// Keys on <see cref="IContentCheckSnapshot.ContentStamp"/>, never
    /// <see cref="IContentCheckSnapshot.VersionId"/>: a draft save changes values in place without
    /// touching the version id, so a version-keyed entry returns the pre-edit verdict for post-edit
    /// content. A check that reads other checks in the run adds what it reads
    /// (<see cref="IContentCheckRunDependency"/>).
    /// </para>
    /// </summary>
    private static string? BuildCacheKey(ResolvedContentCheck check, ContentCheckRunRequest request)
    {
        if (request.Content.ContentStamp is not { } contentStamp)
        {
            return null;
        }

        var assemblyVersion = check.CheckType.GetType().Assembly.GetName().Version;
        var configJson = check.Config.Config?.GetRawText() ?? string.Empty;

        return string.Join(
            '|',
            contentStamp,
            request.Content.Key,
            request.Culture ?? string.Empty,
            request.Segment ?? string.Empty,
            check.CheckType.Alias,
            assemblyVersion,
            configJson,
            (check.CheckType as IContentCheckRunDependency)?.GetRunDependencyKey(request.Checks) ?? string.Empty);
    }
}
