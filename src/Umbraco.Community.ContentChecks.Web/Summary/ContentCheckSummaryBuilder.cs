using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;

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
    private readonly IContentCheckSuggestionWriter? _suggestionWriter;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSummaryBuilder"/> class.
    /// </summary>
    /// <param name="resultService">The stored check results.</param>
    /// <param name="resolutionService">Resolves the live checks of a document.</param>
    /// <param name="guardResolutionService">Resolves whether a missed check blocks a user.</param>
    /// <param name="contentTypeService">Looks up tab, property and element type names.</param>
    /// <param name="dataTypeService">Reads block label templates from block configuration.</param>
    /// <param name="elementSources">Reads blocks out of a block property's value.</param>
    /// <param name="suggestionWriter">Writes suggestions; null when the AI project isn't installed, so no place can be suggested.</param>
    public ContentCheckSummaryBuilder(
        IContentCheckResultService resultService,
        IContentCheckResolutionService resolutionService,
        IGuardResolutionService guardResolutionService,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources,
        IContentCheckSuggestionWriter? suggestionWriter = null)
    {
        _resultService = resultService;
        _resolutionService = resolutionService;
        _guardResolutionService = guardResolutionService;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
        _suggestionWriter = suggestionWriter;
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
        var openTargets = ReCheckableTargets(rows.Select(x => (x.Result, x.Check)));
        var suggest = new SuggestContext(
            openTargets.Count > 0 && _suggestionWriter is not null && await _suggestionWriter.IsAvailableAsync(cancellationToken),
            openTargets);
        var mustFix = await RowsForAsync(names, rows, ContentCheckLocations.IsMustFix, suggest);
        var suggestions = await RowsForAsync(names, rows, ContentCheckLocations.IsSuggestion, suggest);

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

    private static bool IsSkipped(ContentCheckStoredResult stored) => ContentCheckLocations.IsSkipped(stored.Result);

    private static async Task<List<CheckSummaryRow>> RowsForAsync(
        ContentCheckLocationNames names,
        IEnumerable<(ContentCheckStoredResult Result, ResolvedContentCheck Check, RequirementLevel Level)> rows,
        Func<ContentCheckStatus, RequirementLevel, bool> belongsInList,
        SuggestContext suggest)
    {
        var drafts = new List<RowDraft>();
        foreach (var (stored, check, level) in rows)
        {
            // Each finding is judged by its own status: a topic result can fail as a whole while one of
            // its criteria only warns, and that criterion's row belongs in Suggestions.
            foreach (var finding in FindingsOf(stored, check).Where(f => belongsInList(f.Status, level)))
            {
                drafts.Add(await DraftForAsync(names, stored, finding, ContentCheckLocations.LevelRank(level), suggest));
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
    /// What one result says. A result without criteria is one finding, keyed by its check. A result with
    /// criteria is one finding per criterion result that isn't Pass or NotApplicable, keyed
    /// "checkKey:criterionAlias". Two criterion results can share an alias (a criterion that reports
    /// fields and another page separately): they share a key, so the rows merge and no place is lost.
    /// </summary>
    private static IEnumerable<Finding> FindingsOf(ContentCheckStoredResult stored, ResolvedContentCheck check)
    {
        if (stored.Result.Criteria is { } criteria)
        {
            foreach (var criterion in criteria.Where(c => c.Status is not (ContentCheckStatus.Pass or ContentCheckStatus.NotApplicable)))
            {
                var criterionInstruction = FirstNonBlank(criterion.Instruction, criterion.Name, criterion.Alias)!;
                yield return new Finding(
                    $"{stored.CheckKey}:{criterion.Alias}",
                    criterion.Status,
                    criterionInstruction,
                    stored.Result.Guidance,
                    AdviceFor(criterion.Message, criterionInstruction),
                    criterion.Targets,
                    !string.IsNullOrWhiteSpace(criterion.Instruction),
                    IsCriterion: true);
            }

            yield break;
        }

        var instruction = FirstNonBlank(stored.Result.Instruction, check.Name, check.CheckType.Name, check.CheckType.Alias)!;
        yield return new Finding(
            stored.CheckKey.ToString(),
            stored.Result.Status,
            instruction,
            stored.Result.Guidance,
            AdviceFor(stored.Result.Message, instruction),
            stored.Result.Targets ?? [],
            !string.IsNullOrWhiteSpace(stored.Result.Instruction),
            IsCriterion: false);
    }

    // The result's own message, kept per place so a merged row can show what differs. It is not
    // advice when it only repeats the instruction.
    private static string? AdviceFor(string? message, string instruction)
        => string.IsNullOrWhiteSpace(message) || message == instruction ? null : message;

    // Only a criterion names an item; a check's own target has nothing to quote.
    private static string? QuoteOf(Finding finding, ContentCheckTarget target)
        => finding.IsCriterion ? target.Quote ?? target.Element?.Quote : null;

    private static async Task<RowDraft> DraftForAsync(
        ContentCheckLocationNames names, ContentCheckStoredResult stored, Finding finding, int levelRank, SuggestContext suggest)
    {
        // A target with no property says nothing about where; a result with none is about the page.
        var places = new List<PlaceDraft>();
        foreach (var target in finding.Targets.Where(t => !string.IsNullOrEmpty(t.PropertyAlias) || (finding.IsCriterion && t.Element is not null)))
        {
            var element = !finding.IsCriterion || target.Element is null
                ? null
                : new CheckSummaryPlaceElement { Locator = target.Element.Locator, Snippet = target.Element.Snippet };
            if (string.IsNullOrEmpty(target.PropertyAlias))
            {
                // A page-head element names no field: only the locator says where.
                places.Add(new PlaceDraft(
                    new CheckSummaryPlace { PropertyAlias = string.Empty, Culture = target.Culture, Segment = target.Segment, Element = element, Advice = finding.Advice, Quote = QuoteOf(finding, target) },
                    [],
                    [int.MaxValue],
                    null));
                continue;
            }

            // A criterion target names its own block path; a result's path is where its check resolved.
            var fieldPath = finding.IsCriterion ? target.Path ?? stored.Path : stored.Path;
            var described = await names.DescribeAsync(fieldPath, target);
            var place = new CheckSummaryPlace
            {
                PropertyAlias = target.PropertyAlias,
                Culture = target.Culture,
                Segment = target.Segment,
                CanSuggest = suggest.WriterAvailable
                    && ContentCheckFieldLocator.IsSupportedEditor(described.EditorAlias)
                    && suggest.OpenTargets.Any(open => ContentCheckLocations.NamesField(
                        target.PropertyAlias,
                        described.VariesByCulture ? target.Culture : null,
                        described.VariesBySegment ? target.Segment : null,
                        fieldPath,
                        open.Path,
                        open.Target)),
                Element = element,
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
                Quote = QuoteOf(finding, target),
            };
            places.Add(new PlaceDraft(place, described.Where, described.Order, described.BlockTypeName));
        }

        return new RowDraft(
            finding.Key,
            stored.CheckKey,
            stored.CheckTypeAlias,
            finding.Instruction,
            string.IsNullOrWhiteSpace(finding.Guidance) ? null : finding.Guidance,
            levelRank,
            places,
            finding.HasOwnInstruction,
            finding.IsCriterion);
    }

    /// <summary>
    /// What a place needs to know to say whether a suggestion is possible: whether a writer can be used
    /// now (asked once per summary), and the open problems a suggestion can re-check.
    /// </summary>
    private sealed record SuggestContext(bool WriterAvailable, IReadOnlyList<OpenTarget> OpenTargets);

    private sealed record OpenTarget(IReadOnlyList<ContentCheckLocationStep> Path, ContentCheckTarget Target);

    // A field whose only open problems come from checks that read the saved page's HTML can't be
    // re-checked on a suggested value, so nothing is suggested for it. One other open problem is enough.
    // Whether a target names a field is the same rule the suggestion service uses.
    private static IReadOnlyList<OpenTarget> ReCheckableTargets(IEnumerable<(ContentCheckStoredResult Result, ResolvedContentCheck Check)> rows)
    {
        var open = new List<OpenTarget>();
        foreach (var (stored, check) in rows.Where(x => x.Check.CheckType is not IMarkupContentCheck))
        {
            foreach (var finding in FindingsOf(stored, check).Where(f => ContentCheckLocations.IsOpen(f.Status)))
            {
                open.AddRange(finding.Targets
                    .Where(t => !string.IsNullOrEmpty(t.PropertyAlias))
                    .Select(t => new OpenTarget(finding.IsCriterion ? t.Path ?? stored.Path : stored.Path, t)));
            }
        }

        return open;
    }

    private static (CheckSummaryRow Row, int LevelRank, IReadOnlyList<int>? Order) Merge(IGrouping<string, RowDraft> group)
    {
        var first = group.First();

        // Places keep their order within a result; sorting is stable, so places on equal footing stay as stored.
        var places = group
            .SelectMany(d => d.Places)
            .OrderBy(p => p.Order, PageOrder.Instance)
            .ToList();

        // A criterion can report the same target twice (the same missing link used twice in one field,
        // or two results sharing an alias). One place per target: identical ones collapse. Other
        // checks keep every place, as before.
        if (first.IsCriterion)
        {
            places = places.DistinctBy(p => IdentityOf(p.Place)).ToList();
        }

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
            IsWholePage = places.All(p => p.Place.PropertyAlias.Length == 0),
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
        IReadOnlyList<PlaceDraft> Places, bool HasOwnInstruction, bool IsCriterion);

    private static string IdentityOf(CheckSummaryPlace place)
        => string.Join(
            '|',
            place.PropertyAlias,
            place.Culture,
            string.Join('/', place.Path.Select(step => $"{step.PropertyAlias}:{step.ElementKey}")),
            place.Element?.Locator);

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

    private sealed record Finding(
        string Key, ContentCheckStatus Status, string Instruction, string? Guidance, string? Advice,
        IReadOnlyList<ContentCheckTarget> Targets, bool HasOwnInstruction, bool IsCriterion);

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
