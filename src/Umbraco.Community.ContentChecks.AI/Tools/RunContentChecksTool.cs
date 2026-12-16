using System.ComponentModel;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Arguments for the run_content_checks tool.
/// </summary>
internal record RunContentChecksArgs(
    [property: Description("The unique key (GUID) of the content item to run checks against.")]
    Guid ContentKey,

    [property: Description("Optional culture to check (e.g. 'en-US'). Omit for invariant content. On a page that varies by culture, omit it to check every culture, or pass one to check that culture and be told which other cultures have must-fix problems.")]
    string? Culture = null,

    [property: Description("Optional segment to evaluate segmented properties for. Omit unless the content type uses segmentation.")]
    string? Segment = null);

/// <summary>
/// Tool that runs every applicable check policy against a content item and returns the combined
/// report -- the "run the checks and give me a report" half of the
/// non-goal boundary; the calling agent is the one that iterates.
/// </summary>
/// <remarks>
/// One of Content Checks' two ways in to Umbraco.AI: this tool calls the
/// runner in-process for a site that also runs Umbraco.AI directly; a site without Umbraco.AI
/// installed would instead reach the same evaluation through the Management API via the Umbraco
/// MCP.
/// </remarks>
[AITool("run_content_checks", "Run Content Checks", ScopeId = ContentChecksToolScope.ScopeId)]
internal sealed class RunContentChecksTool : AIToolBase<RunContentChecksArgs>
{
    private readonly IUmbracoWriteAuthorizer _writeAuthorizer;
    private readonly IContentService _contentService;
    private readonly ILanguageService _languageService;
    private readonly IContentCheckEvaluationService _evaluationService;
    private readonly IContentCheckAgentRoundTracker _roundTracker;
    private readonly IContentCheckAgentPublishAssessor _publishAssessor;
    private readonly RunContentChecksEntryMapper _entryMapper;

    /// <summary>
    /// Initializes a new instance of the <see cref="RunContentChecksTool"/> class.
    /// </summary>
    /// <param name="writeAuthorizer">Checks the calling user may update the content item, the same rule as saving it.</param>
    /// <param name="contentService">Loads the content item to check.</param>
    /// <param name="languageService">Gives the default language, for a page that varies by culture with none available.</param>
    /// <param name="evaluationService">Runs the checks.</param>
    /// <param name="roundTracker">Counts check rounds per content item, to stop endless retries.</param>
    /// <param name="publishAssessor">Says whether publishing is blocked for the calling user.</param>
    /// <param name="entryMapper">Turns the report into the entries, with check and location names.</param>
    public RunContentChecksTool(
        IUmbracoWriteAuthorizer writeAuthorizer,
        IContentService contentService,
        ILanguageService languageService,
        IContentCheckEvaluationService evaluationService,
        IContentCheckAgentRoundTracker roundTracker,
        IContentCheckAgentPublishAssessor publishAssessor,
        RunContentChecksEntryMapper entryMapper)
    {
        _writeAuthorizer = writeAuthorizer;
        _entryMapper = entryMapper;
        _publishAssessor = publishAssessor;
        _contentService = contentService;
        _languageService = languageService;
        _evaluationService = evaluationService;
        _roundTracker = roundTracker;
    }

    /// <inheritdoc />
    public override string Description =>
        "Runs every applicable content-check policy against a content item and returns a report: " +
        "per check a status (Pass/Warn/Fail/NotEvaluated), its requirement level, feedback, an " +
        "instruction, and where it is (path, culture, segment), plus mustFixCount, suggestionCount " +
        "and publishBlocked for the calling user. " +
        "How to use it: run it after every change you make. To fix an entry, pass its path, culture " +
        "and segment (with the content key) to set_umbraco_content_value, or clear_umbraco_content_value " +
        "to empty it (both take the content key as key). An entry with no path is about the whole page, " +
        "or about a block as a whole rather than one field: its where names it as an editor sees it; " +
        "to add a missing block use add_umbraco_content_item. " +
        "Fix must-fix items first (Mandatory checks that Fail), then the suggestions where it makes " +
        "sense. The content is ready only when mustFixCount is 0 and publishBlocked is false. Never " +
        "publish while publishBlocked is true, or while it is null (it could not be worked out). A " +
        "NotEvaluated entry with reason ShortCircuited was skipped until a blocking check passes; " +
        "with reason Error the check broke, which re-running will not fix. This tool enforces a " +
        "hard cap on how many times it will re-run for the same content item in a row; once you " +
        "hit it, stop iterating and hand the remaining issues to a human. " +
        "On a page that varies by culture there are two ways to run it. With no culture it checks " +
        "every culture: entries carry their own culture, and mustFixCount, suggestionCount and " +
        "publishBlocked cover all of them: publishBlocked is judged across all cultures together " +
        "(true if any culture would be blocked by a guard), and mustFixCount is the real signal, " +
        "since with no guard covering the page publishBlocked stays false. Only results about a " +
        "top-level page property that does not vary by culture are shared, so they appear and are " +
        "counted once, with no culture. Whole-page results and results inside blocks are counted " +
        "per culture, because that content can differ by culture and the tool can't tell otherwise. With a culture it reports that culture alone (counts and publishBlocked cover only " +
        "it) and adds otherCulturesWithMustFix: the other cultures that still have their own " +
        "must-fix problems (shared ones are already in the results you got), each with its " +
        "mustFixCount, but no entries for them. Before publishing " +
        "several cultures, run it with no culture, or once per culture, until that list is empty. " +
        "Segments are never combined: the counts cover only the segment you passed in.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(RunContentChecksArgs args, CancellationToken cancellationToken = default)
    {
        // Authorize before the lookup, so a page the user can't update and one that doesn't exist
        // get the same answer, and neither runs a check or counts a round. The CMS's content and
        // evaluation services don't filter by user. Starting a check needs Update, as saving does.
        var authorization = await _writeAuthorizer.AuthorizeContentAsync(ActionUpdate.ActionLetter, args.ContentKey);
        var content = authorization.IsAuthorized
            ? _contentService.GetById(args.ContentKey)
            : null;
        if (content is null)
        {
            return new RunContentChecksResult(
                Success: false,
                ContentKey: args.ContentKey,
                Round: 0,
                MaxRounds: 0,
                RoundCapReached: false,
                OverallStatus: null,
                Entries: [],
                Message: "You can't check this page, or it doesn't exist.");
        }

        // Loop discipline: the cap is enforced here, as a hard limit, not left to an
        // agent's system prompt to self-police.
        var round = _roundTracker.RecordRound(args.ContentKey, args.Culture, args.Segment);
        if (round.CapReached)
        {
            var capMessage =
                $"This content item has already been checked {round.MaxRounds} times in a row without converging. " +
                "Stop iterating -- report the remaining issues to a human instead of running checks again.";
            return new RunContentChecksResult(
                Success: false,
                ContentKey: args.ContentKey,
                Round: round.Round,
                MaxRounds: round.MaxRounds,
                RoundCapReached: true,
                OverallStatus: null,
                Entries: [],
                Message: capMessage);
        }

        var (runs, otherCultures) = await EvaluateAsync(content, args, cancellationToken);

        // Each culture's report is mapped with its own culture, so a whole-page result still says which one.
        var entries = new List<RunContentChecksEntry>();
        var mustFix = 0;
        var suggestions = 0;
        for (var index = 0; index < runs.Count; index++)
        {
            var (culture, run) = runs[index];
            if (runs.Count > 1 && index == 0)
            {
                // The first pass carries the shared results; they are about no one culture, so they name none.
                var (shared, own) = RunContentChecksCultureScope.Partition(content, run);
                entries.AddRange((await _entryMapper.MapAsync(content, shared, culture, args.Segment, cancellationToken))
                    .Select(e => e with { Culture = null }));
                entries.AddRange(await _entryMapper.MapAsync(content, own, culture, args.Segment, cancellationToken));
            }
            else
            {
                entries.AddRange(await _entryMapper.MapAsync(content, run, culture, args.Segment, cancellationToken));
            }

            var (runMustFix, runSuggestions) = RunContentChecksEntries.Count(run);
            mustFix += runMustFix;
            suggestions += runSuggestions;
        }

        var report = Merge(content.Key, runs.Select(r => r.Report).ToList());
        var publish = await _publishAssessor.AssessAsync(content, report, cancellationToken);

        return new RunContentChecksResult(
            Success: true,
            ContentKey: args.ContentKey,
            Round: round.Round,
            MaxRounds: round.MaxRounds,
            RoundCapReached: false,
            OverallStatus: report.OverallStatus.ToString(),
            Entries: entries,
            Message: null,
            MustFixCount: mustFix,
            SuggestionCount: suggestions,
            PublishBlocked: publish.Blocked,
            PublishBlockedReason: publish.Reason)
        {
            OtherCulturesWithMustFix = otherCultures,
        };
    }

    // On a page that varies by culture, no culture means every available culture (the default language
    // when none is available), merged into one report; a culture means that culture, plus a must-fix
    // count for each other one. Results shared by every culture are taken from the first culture's pass
    // only. Anything else is a single evaluation, as before.
    private async Task<(IReadOnlyList<(string? Culture, ContentCheckAggregateReport Report)> Runs, IReadOnlyList<OtherCultureMustFix> OtherCultures)> EvaluateAsync(
        IContent content, RunContentChecksArgs args, CancellationToken cancellationToken)
    {
        var varies = content.ContentType.VariesByCulture();
        var availableCultures = varies ? content.AvailableCultures.ToList() : [];

        if (string.IsNullOrWhiteSpace(args.Culture))
        {
            var cultures = !varies
                ? [args.Culture]
                : availableCultures.Count > 0
                    ? availableCultures.Cast<string?>().ToList()
                    : [await _languageService.GetDefaultIsoCodeAsync()];
            var runs = new List<(string? Culture, ContentCheckAggregateReport Report)>();
            foreach (var culture in cultures)
            {
                var report = await _evaluationService.EvaluateAsync(content, culture, args.Segment, cancellationToken: cancellationToken);
                runs.Add((culture, varies && runs.Count > 0 ? RunContentChecksCultureScope.WithoutShared(content, report) : report));
            }

            return (runs, []);
        }

        var given = await _evaluationService.EvaluateAsync(content, args.Culture, args.Segment, cancellationToken: cancellationToken);
        var others = new List<OtherCultureMustFix>();
        foreach (var culture in availableCultures.Where(c => !string.Equals(c, args.Culture, StringComparison.OrdinalIgnoreCase)))
        {
            var other = await _evaluationService.EvaluateAsync(content, culture, args.Segment, cancellationToken: cancellationToken);
            var (otherMustFix, _) = RunContentChecksEntries.Count(RunContentChecksCultureScope.WithoutShared(content, other));
            if (otherMustFix > 0)
            {
                others.Add(new OtherCultureMustFix(culture, otherMustFix));
            }
        }

        return ([(args.Culture, given)], others);
    }

    private static ContentCheckAggregateReport Merge(Guid contentKey, IReadOnlyList<ContentCheckAggregateReport> reports) =>
        new()
        {
            ContentKey = contentKey,
            ContentStamp = reports[0].ContentStamp,
            RanAtUtc = reports.Max(r => r.RanAtUtc),
            Entries = reports.SelectMany(r => r.Entries).ToList(),
        };
}

/// <summary>
/// Result of the run_content_checks tool.
/// </summary>
internal record RunContentChecksResult(
    bool Success,
    Guid ContentKey,
    int Round,
    int MaxRounds,
    bool RoundCapReached,
    string? OverallStatus,
    IReadOnlyList<RunContentChecksEntry> Entries,
    string? Message,
    int MustFixCount = 0,
    int SuggestionCount = 0,
    bool? PublishBlocked = null,
    string? PublishBlockedReason = null)
{
    /// <summary>Other cultures with must-fix problems, when a culture was asked for. Empty otherwise.</summary>
    public IReadOnlyList<OtherCultureMustFix> OtherCulturesWithMustFix { get; init; } = [];
}

/// <summary>
/// A culture other than the one asked for that still has must-fix problems.
/// </summary>
/// <param name="Culture">The culture.</param>
/// <param name="MustFixCount">How many must-fix results it has.</param>
internal record OtherCultureMustFix(string Culture, int MustFixCount);
