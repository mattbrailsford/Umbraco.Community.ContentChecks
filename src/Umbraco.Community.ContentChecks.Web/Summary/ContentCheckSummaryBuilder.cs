using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <inheritdoc />
internal sealed class ContentCheckSummaryBuilder : IContentCheckSummaryBuilder
{
    private readonly IContentCheckResultService _resultService;
    private readonly IContentCheckResolutionService _resolutionService;
    private readonly IGuardResolutionService _guardResolutionService;
    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ContentCheckElementSourceCollection _elementSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSummaryBuilder"/> class.
    /// </summary>
    /// <param name="resultService">The stored check results.</param>
    /// <param name="resolutionService">Resolves the live checks of a document.</param>
    /// <param name="guardResolutionService">Resolves whether a missed check blocks a user.</param>
    /// <param name="contentTypeService">Looks up tab, property and element type names.</param>
    /// <param name="dataTypeService">Reads block label templates from block configuration.</param>
    /// <param name="elementSources">Reads blocks out of a block property's value.</param>
    public ContentCheckSummaryBuilder(
        IContentCheckResultService resultService,
        IContentCheckResolutionService resolutionService,
        IGuardResolutionService guardResolutionService,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources)
    {
        _resultService = resultService;
        _resolutionService = resolutionService;
        _guardResolutionService = guardResolutionService;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
    }

    /// <inheritdoc />
    public async Task<CheckSummary> BuildAsync(
        IContent content, string? culture, string? segment, Guid? currentUserKey, CancellationToken cancellationToken)
    {
        var targets = await _resolutionService.ResolveAsync(content, culture, segment, cancellationToken);
        var storedResults = await _resultService.GetByContentKeyAsync(content.Key, culture, segment, cancellationToken);

        // The live level is used, never a stored one, so a policy edit shows without a re-run.
        var liveChecks = ContentCheckLocations.CollapseLiveChecks(targets);

        // The stamp of the content as saved now, as the publish gate takes it. Not read from a root
        // target: none exists when every policy sits on block element types.
        var currentStamp = new ContentCheckSnapshot(content).ContentStamp;

        if (liveChecks.Count == 0)
        {
            return new CheckSummary { State = CheckSummaryState.NoChecks };
        }

        // A stored result whose (path, check) is no longer live is dropped.
        var matched = storedResults
            .Where(r => liveChecks.ContainsKey((ContentCheckLocations.PathKey(r.Path), r.CheckKey)))
            .ToList();

        if (matched.Count == 0)
        {
            var (neverSkipped, neverNotEvaluated) = await BlocksPublishAsync(content, targets, storedResults, currentStamp, currentUserKey, cancellationToken);
            return new CheckSummary
            {
                State = CheckSummaryState.NeverChecked,
                BlocksPublish = neverSkipped || neverNotEvaluated,
                BlocksPublishFromSkipped = neverSkipped,
                BlocksPublishFromNotEvaluated = neverNotEvaluated,
            };
        }

        var latest = matched.MaxBy(r => r.RanAtUtc)!;

        var rows = matched
            .Select(r =>
            {
                var check = liveChecks[(ContentCheckLocations.PathKey(r.Path), r.CheckKey)];
                return (Result: r, Check: check, Level: check.RequirementLevel);
            })
            .ToList();

        var names = await ContentCheckLocationNames.CreateAsync(_contentTypeService, _dataTypeService, _elementSources, content);
        var mustFix = await RowsForAsync(
            names,
            rows.Where(x => ContentCheckLocations.IsMustFix(x.Result.Result.Status, x.Level)));
        var suggestions = await RowsForAsync(
            names,
            rows
                .Where(x => ContentCheckLocations.IsSuggestion(x.Result.Result.Status, x.Level))
                .OrderBy(x => ContentCheckLocations.LevelRank(x.Level)));

        var (blocksSkipped, blocksNotEvaluated) = await BlocksPublishAsync(content, targets, storedResults, currentStamp, currentUserKey, cancellationToken);
        return new CheckSummary
        {
            State = CheckSummaryState.Checked,

            // EF Core round-trips DateTime columns with Kind = Unspecified; callers need UTC.
            CheckedAtUtc = DateTime.SpecifyKind(latest.RanAtUtc, DateTimeKind.Utc),
            IsStale = latest.ContentStamp != currentStamp,
            MustFix = mustFix,
            Suggestions = suggestions,
            PassedCount = matched.Count(r => r.Result.Status is ContentCheckStatus.Pass or ContentCheckStatus.NotApplicable),
            NotEvaluatedCount = matched.Count(r => r.Result.Status == ContentCheckStatus.NotEvaluated && !IsSkipped(r)),
            SkippedCount = matched.Count(IsSkipped),
            SkippedMandatoryCount = rows.Count(x => IsSkipped(x.Result) && x.Level == RequirementLevel.Mandatory),
            TotalCount = matched.Count,
            BlocksPublish = blocksSkipped || blocksNotEvaluated,
            BlocksPublishFromSkipped = blocksSkipped,
            BlocksPublishFromNotEvaluated = blocksNotEvaluated,
        };
    }

    private static bool IsSkipped(ContentCheckStoredResult stored) =>
        stored.Result is { Status: ContentCheckStatus.NotEvaluated, NotEvaluatedReason: ContentCheckNotEvaluatedReason.ShortCircuited };

    private static async Task<List<CheckSummaryRow>> RowsForAsync(
        ContentCheckLocationNames names,
        IEnumerable<(ContentCheckStoredResult Result, ResolvedContentCheck Check, RequirementLevel Level)> rows)
    {
        var drafts = new List<RowDraft>();
        foreach (var (stored, check, level) in rows)
        {
            foreach (var finding in FindingsOf(stored, check))
            {
                drafts.Add(await DraftForAsync(names, stored, finding, ContentCheckLocations.LevelRank(level)));
            }
        }

        // One row per key; then the row's best level, then page order, whole-page rows last within a
        // level. Rows are merged by key, never by field path: two places in one field stay two places.
        return drafts
            .GroupBy(d => d.Key)
            .Select(Merge)
            .OrderBy(r => r.LevelRank)
            .ThenBy(r => r.Order is null ? 1 : 0)
            .ThenBy(r => r.Order, PageOrder.Instance)
            .Select(r => r.Row)
            .ToList();
    }

    /// <summary>
    /// What one result says. A result is one finding today; reading it through this seam lets a later
    /// layer that yields several findings per result add rows without changing the row building.
    /// </summary>
    private static IEnumerable<Finding> FindingsOf(ContentCheckStoredResult stored, ResolvedContentCheck check)
    {
        var instruction = FirstNonBlank(stored.Result.Instruction, check.Name, check.CheckType.Name, check.CheckType.Alias)!;

        // The result's own message, kept per place so a merged row can show what differs. It is not
        // advice when it only repeats the instruction.
        var advice = string.IsNullOrWhiteSpace(stored.Result.Message) || stored.Result.Message == instruction
            ? null
            : stored.Result.Message;
        yield return new Finding(instruction, stored.Result.Guidance, advice, stored.Result.Targets ?? [], !string.IsNullOrWhiteSpace(stored.Result.Instruction));
    }

    private static async Task<RowDraft> DraftForAsync(
        ContentCheckLocationNames names, ContentCheckStoredResult stored, Finding finding, int levelRank)
    {
        // A target with no property says nothing about where; a result with none is about the page.
        var places = new List<PlaceDraft>();
        foreach (var target in finding.Targets.Where(t => !string.IsNullOrEmpty(t.PropertyAlias)))
        {
            var described = await names.DescribeAsync(stored.Path, target);
            var place = new CheckSummaryPlace
            {
                PropertyAlias = target.PropertyAlias!,
                Culture = target.Culture,
                TabAlias = described.TabAlias,
                Path = described.Steps
                    .Select(step => new CheckSummaryPathStep
                    {
                        PropertyAlias = step.PropertyAlias,
                        ElementKey = step.ElementKey,
                        LabelTemplate = step.LabelTemplate,
                        FallbackLabel = step.FallbackLabel,
                    })
                    .ToList(),
                Advice = finding.Advice,
            };
            places.Add(new PlaceDraft(place, described.Where, described.Order, described.BlockTypeName));
        }

        return new RowDraft(
            stored.CheckKey.ToString(),
            stored.CheckKey,
            stored.CheckTypeAlias,
            finding.Instruction,
            string.IsNullOrWhiteSpace(finding.Guidance) ? null : finding.Guidance,
            levelRank,
            places,
            finding.HasOwnInstruction);
    }

    private static (CheckSummaryRow Row, int LevelRank, IReadOnlyList<int>? Order) Merge(IGrouping<string, RowDraft> group)
    {
        var first = group.First();

        // Places keep their order within a result; sorting is stable, so places on equal footing stay as stored.
        var places = group
            .SelectMany(d => d.Places)
            .OrderBy(p => p.Order, PageOrder.Instance)
            .ToList();

        // Guidance is the check's reference text: kept only when every result in the row says the same.
        var guidance = group.Select(d => d.Guidance).Distinct().Count() == 1 ? first.Guidance : null;

        var row = new CheckSummaryRow
        {
            Key = first.Key,
            CheckKey = first.CheckKey,
            CheckTypeAlias = first.CheckTypeAlias,
            Instruction = InstructionFor(first, places),
            NamesBlock = NamesBlock(first, places),
            Guidance = guidance,
            Where = SharedWhere(places),
            Places = places.Select(p => p.Place).ToList(),
            IsWholePage = places.Count == 0,
        };
        return (row, group.Min(d => d.LevelRank), places.Count == 0 ? null : places[0].Order);
    }

    /// <summary>
    /// Only the required-property check's own "Add ..." instruction is finished with where the field is; other
    /// checks word their own instruction. A result with no instruction of its own (stored before results
    /// had one) shows the check's name, which is no open sentence, so it is left as it is.
    /// </summary>
    private static bool IsAddInstruction(RowDraft draft)
        => draft.HasOwnInstruction && draft.CheckTypeAlias == RequiredPropertyCheck.CheckAlias;

    private static bool AllInBlocks(IReadOnlyList<PlaceDraft> places) => places.Count > 0 && places.All(p => p.Place.Path.Count > 0);

    private static bool NamesBlock(RowDraft draft, IReadOnlyList<PlaceDraft> places)
        => IsAddInstruction(draft) && places.Count == 1 && AllInBlocks(places);

    /// <summary>
    /// The row's text. A merged "Add ..." row says how many blocks: "Add an icon to 2 cards" when they
    /// share a block type, "Add an icon in 3 places" when they don't.
    /// </summary>
    private static string InstructionFor(RowDraft draft, IReadOnlyList<PlaceDraft> places)
    {
        if (!IsAddInstruction(draft) || places.Count < 2 || !AllInBlocks(places))
        {
            return draft.Instruction;
        }

        var typeNames = places.Select(p => p.BlockTypeName).Distinct().ToList();
        return typeNames is [{ } typeName]
            ? $"{draft.Instruction} to {places.Count} {EnglishWording.Plural(EnglishWording.MidSentence(typeName))}"
            : $"{draft.Instruction} in {places.Count} places";
    }

    /// <summary>
    /// Compares two places' positions on the page, step by step.
    /// </summary>
    private sealed class PageOrder : IComparer<IReadOnlyList<int>?>
    {
        public static readonly PageOrder Instance = new();

        public int Compare(IReadOnlyList<int>? x, IReadOnlyList<int>? y)
        {
            if (x is null || y is null)
            {
                return (x is null ? 1 : 0) - (y is null ? 1 : 0);
            }

            for (var i = 0; i < Math.Min(x.Count, y.Count); i++)
            {
                if (x[i] != y[i])
                {
                    return x[i].CompareTo(y[i]);
                }
            }

            return x.Count.CompareTo(y.Count);
        }
    }

    private sealed record PlaceDraft(CheckSummaryPlace Place, IReadOnlyList<string> Where, IReadOnlyList<int> Order, string? BlockTypeName);

    private sealed record RowDraft(
        string Key, Guid CheckKey, string CheckTypeAlias, string Instruction, string? Guidance, int LevelRank,
        IReadOnlyList<PlaceDraft> Places, bool HasOwnInstruction);

    /// <summary>
    /// The part of where that all the places share. Each entry of a place's where is paired with what it
    /// stands for (tab, block property, block key, field), and entries match by that, never by name or
    /// position: two blocks both called "Card", or two properties both called "Cards", are different places.
    /// </summary>
    private static IReadOnlyList<string> SharedWhere(IReadOnlyList<PlaceDraft> places)
    {
        if (places.Count == 0)
        {
            return [];
        }

        var identities = places.Select(IdentitiesOf).ToList();
        var length = places[0].Where.Count;
        foreach (var other in identities.Skip(1))
        {
            length = Math.Min(length, identities[0].Zip(other).TakeWhile(pair => pair.First == pair.Second).Count());
        }

        // Names must agree too: the same tab or field can be called differently per culture.
        return CommonPrefix(places.Select(p => p.Where).ToList()).Take(length).ToList();
    }

    /// <summary>
    /// What each entry of a place's where stands for, in the order where lists them: the tab (when the
    /// field is on one), a block property and a block per step, then the field itself for a top-level field.
    /// </summary>
    private static IReadOnlyList<string> IdentitiesOf(PlaceDraft draft)
    {
        var place = draft.Place;
        var identities = new List<string>();
        if (place.TabAlias is not null)
        {
            identities.Add($"tab:{place.TabAlias}");
        }

        foreach (var step in place.Path)
        {
            identities.Add($"property:{step.PropertyAlias}");
            identities.Add($"block:{step.ElementKey}");
        }

        if (place.Path.Count == 0)
        {
            identities.Add($"field:{place.PropertyAlias}");
        }

        return identities;
    }

    private static IReadOnlyList<string> CommonPrefix(IReadOnlyList<IReadOnlyList<string>> lists)
    {
        if (lists.Count == 0)
        {
            return [];
        }

        var prefix = lists[0].ToList();
        foreach (var list in lists.Skip(1))
        {
            var length = prefix.Zip(list).TakeWhile(pair => pair.First == pair.Second).Count();
            prefix.RemoveRange(length, prefix.Count - length);
        }

        return prefix;
    }

    private static string? FirstNonBlank(params string?[] values) => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    private sealed record Finding(string Instruction, string? Guidance, string? Advice, IReadOnlyList<ContentCheckTarget> Targets, bool HasOwnInstruction);

    /// <summary>
    /// Whether a fail-closed live check missed (no fresh result, or a fresh one not evaluated) and the
    /// guard resolves Block for that check's level and this user, split by cause: a skipped check (its
    /// result was short-circuited) or any other miss. What counts as a miss is the publish gate's own
    /// reading (<see cref="ContentCheckLocations.Reconcile"/>), and the guard rules aren't re-derived:
    /// <see cref="IGuardResolutionService"/> answers. Real failures don't count here.
    /// </summary>
    private async Task<(bool FromSkipped, bool FromNotEvaluated)> BlocksPublishAsync(
        IContent content,
        IReadOnlyList<ContentCheckResolvedTarget> targets,
        IReadOnlyList<ContentCheckStoredResult> storedResults,
        string? currentStamp,
        Guid? currentUserKey,
        CancellationToken cancellationToken)
    {
        var fromSkipped = false;
        var fromNotEvaluated = false;

        foreach (var missed in ContentCheckLocations.Reconcile(targets, storedResults, currentStamp).Where(r => r.IsMissedFailClosed))
        {
            var skipped = missed.IsSkipped;
            if (skipped ? fromSkipped : fromNotEvaluated)
            {
                continue;
            }

            var response = await _guardResolutionService.ResolveResponseAsync(
                content, missed.Check.RequirementLevel, currentUserKey, cancellationToken);
            if (response == ContentCheckResponse.Block)
            {
                fromSkipped |= skipped;
                fromNotEvaluated |= !skipped;
                if (fromSkipped && fromNotEvaluated)
                {
                    break;
                }
            }
        }

        return (fromSkipped, fromNotEvaluated);
    }
}
