using System.ComponentModel;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Arguments for the run_content_checks tool.
/// </summary>
public record RunContentChecksArgs(
    [property: Description("The unique key (GUID) of the content item to run checks against.")]
    Guid ContentKey,

    [property: Description("Optional culture to evaluate variant properties for (e.g. 'en-US'). Omit for invariant content.")]
    string? Culture = null,

    [property: Description("Optional segment to evaluate segmented properties for. Omit unless the content type uses segmentation.")]
    string? Segment = null);

/// <summary>
/// Tool that runs every applicable check policy against a content item and returns the combined
/// report -- the "run the checks and give me a report" half of docs/overview.md §2's non-goal
/// boundary; the calling agent is the one that iterates.
/// </summary>
/// <remarks>
/// One of Content Checks' two ways in to Umbraco.AI (docs/overview.md §6): this tool calls the
/// runner in-process for a site that also runs Umbraco.AI directly; a site without Umbraco.AI
/// installed would instead reach the same evaluation through the Management API via the Umbraco
/// MCP.
/// </remarks>
[AITool("run_content_checks", "Run Content Checks", ScopeId = ContentChecksToolScope.ScopeId)]
public sealed class RunContentChecksTool : AIToolBase<RunContentChecksArgs>
{
    private readonly IUmbracoReadAuthorizer _readAuthorizer;
    private readonly IContentService _contentService;
    private readonly IContentCheckEvaluationService _evaluationService;
    private readonly IContentCheckAgentRoundTracker _roundTracker;
    private readonly IContentCheckPolicyService _policyService;
    private readonly ContentCheckCollection _checks;
    private readonly IContentCheckAgentPublishAssessor _publishAssessor;
    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ContentCheckElementSourceCollection _elementSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="RunContentChecksTool"/> class.
    /// </summary>
    /// <param name="readAuthorizer">Checks the calling user may browse the content item.</param>
    /// <param name="contentService">Loads the content item to check.</param>
    /// <param name="evaluationService">Runs the checks.</param>
    /// <param name="roundTracker">Counts check rounds per content item, to stop endless retries.</param>
    /// <param name="policyService">Reads the policies, for each check's display name.</param>
    /// <param name="checks">The check types, for a check's type name when it has no name of its own.</param>
    /// <param name="publishAssessor">Says whether publishing is blocked for the calling user.</param>
    /// <param name="contentTypeService">Looks up the tab, field and block names for <c>where</c>.</param>
    /// <param name="dataTypeService">Reads block label templates, for block names.</param>
    /// <param name="elementSources">Reads blocks out of a block property's value, for block names.</param>
    public RunContentChecksTool(
        IUmbracoReadAuthorizer readAuthorizer,
        IContentService contentService,
        IContentCheckEvaluationService evaluationService,
        IContentCheckAgentRoundTracker roundTracker,
        IContentCheckPolicyService policyService,
        ContentCheckCollection checks,
        IContentCheckAgentPublishAssessor publishAssessor,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources)
    {
        _readAuthorizer = readAuthorizer;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
        _policyService = policyService;
        _checks = checks;
        _publishAssessor = publishAssessor;
        _contentService = contentService;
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
        "hit it, stop iterating and hand the remaining issues to a human.";

    /// <inheritdoc />
    protected override async Task<object> ExecuteAsync(RunContentChecksArgs args, CancellationToken cancellationToken = default)
    {
        // Authorize before the lookup, so a page the user can't browse and one that doesn't exist
        // get the same answer, and neither runs a check or counts a round. The CMS's content and
        // evaluation services don't filter by user.
        var content = await _readAuthorizer.CanReadContentAsync(args.ContentKey)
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

        // Loop discipline (finding G2): the cap is enforced here, as a hard limit, not left to an
        // agent's system prompt to self-police. See docs/ai-integration-spec.md's build checklist.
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

        var report = await _evaluationService.EvaluateAsync(
            content, args.Culture, args.Segment, cancellationToken: cancellationToken);

        var policies = await _policyService.GetAllPoliciesAsync(cancellationToken);
        var policyCheckNames = policies
            .SelectMany(p => p.Checks)
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Key)
            .ToDictionary(g => g.Key, g => g.First().Name!);

        var names = await ContentCheckLocationNames.CreateAsync(_contentTypeService, _dataTypeService, _elementSources, content);
        var entries = await RunContentChecksEntries.MapAsync(
            report,
            (checkKey, alias) => policyCheckNames.TryGetValue(checkKey, out var name)
                ? name
                : _checks.GetByAlias(alias)?.Name ?? alias,
            names,
            args.Culture,
            args.Segment);
        var (mustFix, suggestions) = RunContentChecksEntries.Count(report);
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
            PublishBlockedReason: publish.Reason);
    }
}

/// <summary>
/// Result of the run_content_checks tool.
/// </summary>
public record RunContentChecksResult(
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
    string? PublishBlockedReason = null);
