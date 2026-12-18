using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <inheritdoc />
internal sealed class ContentCheckSuggestionService : IContentCheckSuggestionService
{
    private readonly ContentCheckFieldLocator _locator;
    private readonly ContentCheckOpenProblemFinder _problemFinder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSuggestionService"/> class.
    /// </summary>
    /// <param name="locator">Finds the field in the page or its blocks.</param>
    /// <param name="problemFinder">Finds the field's open problems.</param>
    public ContentCheckSuggestionService(ContentCheckFieldLocator locator, ContentCheckOpenProblemFinder problemFinder)
    {
        _locator = locator;
        _problemFinder = problemFinder;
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

        var problems = await FindOpenProblemsAsync(page, located.Field, path, topLevelValue, culture, segment, cancellationToken);
        if (problems.Count == 0)
        {
            return Attempt.SucceedWithStatus(
                ContentCheckSuggestionOperationStatus.Success,
                new ContentCheckSuggestionOutcome(ContentCheckSuggestionStatus.NothingToFix, null, null, null, [], [], [], null));
        }

        // The writer call and the re-check loop come next; until then no writer is asked.
        return Attempt.FailWithStatus(
            ContentCheckSuggestionOperationStatus.WriterUnavailable,
            new ContentCheckSuggestionOutcome(
                ContentCheckSuggestionStatus.NoPassingValue, null, null, null, [], problems.Select(p => p.Instruction).ToList(), [], null));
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
        var topAlias = path.Count > 0 ? path[0].PropertyAlias : field.PropertyAlias;
        var topProperty = page.Properties.FirstOrDefault(p => string.Equals(p.Alias, topAlias, StringComparison.OrdinalIgnoreCase));
        var topCulture = topProperty?.PropertyType.VariesByCulture() == true ? culture : null;
        var topSegment = topProperty?.PropertyType.VariesBySegment() == true ? segment : null;
        var valueOverride = new ContentCheckValueOverride(topAlias, topCulture, topSegment, topLevelValue);

        // The saved page's own value of the field, to tell whether the editor has changed it.
        var savedTopValue = page.GetValue<string>(topAlias, topCulture, topSegment);
        var saved = await _locator.FindFieldAsync(page, field.PropertyAlias, path, savedTopValue, culture, segment);
        var isSavedValue = saved.Field is not null && string.Equals(saved.Field.Value, field.Value, StringComparison.Ordinal);

        return await _problemFinder.FindProblemsAsync(page, field, path, valueOverride, isSavedValue, culture, segment, cancellationToken);
    }
}
