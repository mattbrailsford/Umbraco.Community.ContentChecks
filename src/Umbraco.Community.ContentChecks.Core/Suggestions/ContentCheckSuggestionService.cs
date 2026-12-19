using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <inheritdoc />
internal sealed class ContentCheckSuggestionService : IContentCheckSuggestionService
{
    // A request asks the writer at most this often: once, and once more with what is still open.
    private const int MaxWriterCalls = 2;

    private readonly ContentCheckFieldLocator _locator;
    private readonly ContentCheckOpenProblemFinder _problemFinder;
    private readonly IContentCheckSuggestionWriter? _writer;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSuggestionService"/> class.
    /// </summary>
    /// <param name="locator">Finds the field in the page or its blocks.</param>
    /// <param name="problemFinder">Finds the field's open problems, and re-checks a new value.</param>
    /// <param name="writer">Writes a new value, or null when no writer is registered.</param>
    public ContentCheckSuggestionService(
        ContentCheckFieldLocator locator,
        ContentCheckOpenProblemFinder problemFinder,
        IContentCheckSuggestionWriter? writer = null)
    {
        _locator = locator;
        _problemFinder = problemFinder;
        _writer = writer;
    }

    /// <inheritdoc />
    public async Task<Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus>> SuggestAsync(
        IContent page,
        string fieldAlias,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment,
        IReadOnlyList<string> earlierSuggestions,
        CancellationToken cancellationToken)
    {
        var located = await _locator.FindFieldAsync(page, fieldAlias, path, topLevelValue, culture, segment);
        if (located.Field is null)
        {
            return Attempt.FailWithStatus(
                located.Status == ContentCheckFieldLookupStatus.Unsupported
                    ? ContentCheckSuggestionOperationStatus.FieldUnsupported
                    : ContentCheckSuggestionOperationStatus.FieldNotFound,
                new ContentCheckSuggestionOutcome(ContentCheckSuggestionStatus.NothingToFix, null, null, null, [], [], [], null));
        }

        // The summary asks the same question before it offers a suggestion.
        if (!ContentCheckSuggestibility.HasTheCultureItNeeds(located.Field.VariesByCulture, culture))
        {
            return Attempt.SucceedWithStatus(
                ContentCheckSuggestionOperationStatus.Success,
                new ContentCheckSuggestionOutcome(ContentCheckSuggestionStatus.NotReCheckable, null, located.Field.Value, null, [], [], [], null, ValueIsJson: ContentCheckRichTextValue.IsRichText(located.Field.EditorAlias)));
        }

        var problems = await FindOpenProblemsAsync(page, located.Field, path, topLevelValue, culture, segment, cancellationToken);
        if (problems.Count == 0)
        {
            return Attempt.SucceedWithStatus(
                ContentCheckSuggestionOperationStatus.Success,
                new ContentCheckSuggestionOutcome(ContentCheckSuggestionStatus.NothingToFix, null, null, null, [], [], [], null));
        }

        // Page-HTML problems can't be judged on a value that isn't saved, so with only those there is
        // nothing a suggestion could be proved to fix.
        if (problems.All(p => p.IsPageHtml))
        {
            return Attempt.SucceedWithStatus(
                ContentCheckSuggestionOperationStatus.Success,
                new ContentCheckSuggestionOutcome(
                    ContentCheckSuggestionStatus.NotReCheckable,
                    null,
                    located.Field.Value,
                    null,
                    [],
                    [],
                    problems.Select(p => p.Instruction).Distinct().ToList(),
                    null,
                    ValueIsJson: ContentCheckRichTextValue.IsRichText(located.Field.EditorAlias)));
        }

        if (_writer is null || !await _writer.IsAvailableAsync(cancellationToken))
        {
            return Attempt.FailWithStatus(
                ContentCheckSuggestionOperationStatus.WriterUnavailable, ContentCheckSuggestionOutcome.WriterUnavailable());
        }

        return await WriteUntilPassingAsync(
            _writer, page, located.Field, path, topLevelValue, culture, segment, problems, earlierSuggestions, cancellationToken);
    }

    /// <summary>
    /// Finds the open problems that name the field, for the value now in the editor.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="field">The field, as located in the value now.</param>
    /// <param name="path">The blocks leading to the field.</param>
    /// <param name="topLevelValue">The top-level property's value now.</param>
    /// <param name="culture">The culture asked for, or null.</param>
    /// <param name="segment">The segment asked for, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The open problems, ordered Mandatory, Recommended, Optional.</returns>
    internal async Task<IReadOnlyList<ContentCheckOpenProblem>> FindOpenProblemsAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
    {
        var valueOverride = OverrideFor(page, field, path, topLevelValue, culture, segment);
        var topAlias = valueOverride.PropertyAlias;
        var topCulture = valueOverride.Culture;
        var topSegment = valueOverride.Segment;

        // The saved page's own value of the field, to tell whether the editor has changed it.
        var savedTopValue = page.GetValue<string>(topAlias, topCulture, topSegment);
        var saved = await _locator.FindFieldAsync(page, field.PropertyAlias, path, savedTopValue, culture, segment);
        var isSavedValue = saved.Field is not null && string.Equals(saved.Field.Value, field.Value, StringComparison.Ordinal);

        return await _problemFinder.FindProblemsAsync(page, field, path, valueOverride, isSavedValue, culture, segment, cancellationToken);
    }

    private static ContentCheckValueOverride OverrideFor(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment)
    {
        // Narrowed by the property's own variance, as the resolution pass narrows what it reads.
        var topAlias = path.Count > 0 ? path[0].PropertyAlias : field.PropertyAlias;
        var topProperty = page.Properties.FirstOrDefault(p => string.Equals(p.Alias, topAlias, StringComparison.OrdinalIgnoreCase));
        return new ContentCheckValueOverride(
            topAlias,
            topProperty?.PropertyType.VariesByCulture() == true ? culture : null,
            topProperty?.PropertyType.VariesBySegment() == true ? segment : null,
            topLevelValue);
    }

    private async Task<Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus>> WriteUntilPassingAsync(
        IContentCheckSuggestionWriter writer,
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment,
        IReadOnlyList<ContentCheckOpenProblem> problems,
        IReadOnlyList<string> earlierSuggestions,
        CancellationToken cancellationToken)
    {
        // Page-HTML problems can't be judged on a value that isn't saved: the writer still hears about
        // them, but they are only checked after Save.
        var pageHtml = problems.Where(p => p.IsPageHtml).Select(p => p.ToSuggestionProblem()).ToList();
        var notReChecked = pageHtml.Select(p => p.Instruction).Distinct().ToList();
        var reCheckable = problems.Where(p => !p.IsPageHtml).ToList();

        var context = new ContentCheckSuggestionPageContext(
            (culture is null ? page.Name : page.GetCultureName(culture) ?? page.Name) ?? string.Empty,
            field.FieldName,
            field.OtherFields ?? []);
        var toFix = problems.Select(p => p.ToSuggestionProblem()).ToList();
        var tried = earlierSuggestions.ToList();
        IReadOnlyList<string> stillOpen = reCheckable.Select(p => p.Instruction).Distinct().ToList();

        for (var call = 0; call < MaxWriterCalls; call++)
        {
            var written = await writer.WriteAsync(
                new ContentCheckSuggestionWriteRequest(field, toFix, context, tried), cancellationToken);

            if (written.Status == ContentCheckSuggestionWriteStatus.Declined)
            {
                return Attempt.SucceedWithStatus(
                    ContentCheckSuggestionOperationStatus.Success,
                    new ContentCheckSuggestionOutcome(
                        ContentCheckSuggestionStatus.Declined, null, field.Value, null, [], stillOpen, notReChecked, written.Reason, ValueIsJson: ContentCheckRichTextValue.IsRichText(field.EditorAlias)));
            }

            if (written.Status == ContentCheckSuggestionWriteStatus.Failed)
            {
                return Attempt.FailWithStatus(
                    ContentCheckSuggestionOperationStatus.WriterFailed,
                    ContentCheckSuggestionOutcome.WriterFailed(
                        written.FailureCategory ?? ContentCheckSuggestionFailureCategory.Unknown, written.Details));
            }

            var value = written.Value!;
            var newTopLevel = await writer.PlaceAsync(page, topLevelValue, path, field.PropertyAlias, field.EditorAlias, value, culture, segment, cancellationToken);
            var review = await ReCheckAsync(
                page, field, path, newTopLevel, culture, segment, reCheckable, cancellationToken);

            var display = DisplayValueOf(field, value);
            if (review.Fixed.Count > 0 && review.NewlyFailing.Count == 0 && review.Violations.Count == 0)
            {
                return Attempt.SucceedWithStatus(
                    ContentCheckSuggestionOperationStatus.Success,
                    new ContentCheckSuggestionOutcome(
                        ContentCheckSuggestionStatus.Suggested,
                        value,
                        field.Value,
                        display,
                        Instructions(review.Fixed),
                        Instructions(review.StillOpen),
                        notReChecked,
                        null,
                        ValueIsJson: ContentCheckRichTextValue.IsRichText(field.EditorAlias)));
            }

            // One more try: what is still open, what this value broke, and what it must keep to.
            stillOpen = Instructions(review.StillOpen.Concat(review.NewlyFailing).Select(p => p.ToSuggestionProblem())
                .Concat(review.Violations));
            toFix = review.StillOpen.Concat(review.NewlyFailing).Select(p => p.ToSuggestionProblem())
                .Concat(review.Violations)
                .Concat(pageHtml)
                .OrderBy(p => ContentCheckLocations.LevelRank(p.RequirementLevel))
                .ToList();
            tried.Add(display ?? value);
        }

        return Attempt.SucceedWithStatus(
            ContentCheckSuggestionOperationStatus.Success,
            new ContentCheckSuggestionOutcome(
                ContentCheckSuggestionStatus.NoPassingValue, null, field.Value, null, [], stillOpen, notReChecked, null, ValueIsJson: ContentCheckRichTextValue.IsRichText(field.EditorAlias)));
    }

    // Re-checks one written value in memory: what it fixes, what is still open, what it newly breaks,
    // and whether it breaks the field's own limits.
    private async Task<ReCheckReview> ReCheckAsync(
        IContent page,
        ContentCheckLocatedField field,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? newTopLevel,
        string? culture,
        string? segment,
        IReadOnlyList<ContentCheckOpenProblem> before,
        CancellationToken cancellationToken)
    {
        var located = await _locator.FindFieldAsync(page, field.PropertyAlias, path, newTopLevel, culture, segment);
        if (located.Field is null)
        {
            // The value didn't land where the field is: it can't be judged, so it fails.
            return new ReCheckReview(
                [],
                before,
                [],
                [new ContentCheckSuggestionProblem("Keep the field where it is", RequirementLevel.Mandatory)]);
        }

        var newField = located.Field;

        var reCheck = await _problemFinder.ReCheckAsync(
            page,
            newField,
            path,
            OverrideFor(page, field, path, newTopLevel, culture, segment),
            culture,
            segment,
            before.Select(p => p.CheckKey).ToHashSet(),
            cancellationToken);

        var stillOpenIdentities = reCheck.Select(p => p.Identity).ToHashSet();
        var beforeIdentities = before.Select(p => p.Identity).ToHashSet();

        bool IsStillOpen(ContentCheckOpenProblem p) => stillOpenIdentities.Contains(p.Identity);

        var violations = new List<ContentCheckSuggestionProblem>();
        if (field.MaxLength is { } maxLength && (newField.Value?.Length ?? 0) > maxLength)
        {
            violations.Add(new ContentCheckSuggestionProblem($"Keep it to {maxLength} characters or fewer", RequirementLevel.Mandatory));
        }

        if (ContentCheckRichTextValue.IsRichText(field.EditorAlias)
            && !ContentCheckRichTextValue.BlockKeysOf(newField.Value).IsSupersetOf(ContentCheckRichTextValue.BlockKeysOf(field.Value)))
        {
            violations.Add(new ContentCheckSuggestionProblem("Keep every block that is in the rich text", RequirementLevel.Mandatory));
        }

        return new ReCheckReview(
            before.Where(p => !IsStillOpen(p)).ToList(),
            before.Where(IsStillOpen).ToList(),
            reCheck.Where(p => !beforeIdentities.Contains(p.Identity)).ToList(),
            violations);
    }

    private static string? DisplayValueOf(ContentCheckLocatedField field, string value)
        => ContentCheckRichTextValue.IsRichText(field.EditorAlias)
            ? ContentCheckRichTextValue.MarkupOf(value)
            : value;

    private static List<string> Instructions(IEnumerable<ContentCheckOpenProblem> problems)
        => Instructions(problems.Select(p => p.ToSuggestionProblem()));

    private static List<string> Instructions(IEnumerable<ContentCheckSuggestionProblem> problems)
        => problems.Select(p => p.Instruction).Distinct().ToList();

    private sealed record ReCheckReview(
        IReadOnlyList<ContentCheckOpenProblem> Fixed,
        IReadOnlyList<ContentCheckOpenProblem> StillOpen,
        IReadOnlyList<ContentCheckOpenProblem> NewlyFailing,
        IReadOnlyList<ContentCheckSuggestionProblem> Violations);
}
