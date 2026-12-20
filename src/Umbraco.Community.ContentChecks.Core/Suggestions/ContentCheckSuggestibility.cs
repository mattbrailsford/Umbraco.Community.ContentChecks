using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Decides which places of a check summary can get a suggestion, by the same rules the suggestion
/// service applies when it is asked for one.
/// </summary>
internal sealed class ContentCheckSuggestibility
{
    private readonly IContentCheckSuggestionWriter? _writer;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSuggestibility"/> class.
    /// </summary>
    /// <param name="writer">Writes suggestions; null when no writer is registered, so no place can be suggested.</param>
    public ContentCheckSuggestibility(IContentCheckSuggestionWriter? writer = null) => _writer = writer;

    /// <summary>
    /// Whether a field can be suggested for in the culture asked for. A culture-variant field needs a
    /// culture to say which of its values is meant. The summary and the service both ask this.
    /// </summary>
    /// <param name="variesByCulture">Whether the field's property varies by culture.</param>
    /// <param name="culture">The culture asked for, or null.</param>
    /// <returns>True when the field has the culture it needs.</returns>
    public static bool HasTheCultureItNeeds(bool variesByCulture, string? culture) => !variesByCulture || culture is not null;

    /// <summary>
    /// Works out what a summary's stored results allow. Asks the writer whether it can be used at most once.
    /// </summary>
    /// <param name="results">The stored results with their live checks.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What the results allow.</returns>
    public async Task<ContentCheckSuggestionEligibility> EligibilityOfAsync(
        IEnumerable<(ContentCheckStoredResult Result, ResolvedContentCheck Check)> results,
        CancellationToken cancellationToken)
    {
        // A field whose only open problems come from checks that read the saved page's HTML can't be
        // re-checked on a suggested value, so nothing is suggested for it. One other open problem is enough.
        var open = results
            .Where(x => x.Check.CheckType is not IMarkupContentCheck)
            .SelectMany(x => ContentCheckOpenFindings
                .Of(x.Result.Path, x.Result.CheckTypeAlias, x.Check.Name, x.Check.CheckType.Name, x.Result.Result)
                .SelectMany(f => f.Places))
            .ToList();

        var available = open.Count > 0 && _writer is not null && await _writer.IsAvailableAsync(cancellationToken);
        return new ContentCheckSuggestionEligibility(available, open);
    }
}

/// <summary>
/// What a summary's results allow: which places can get a suggestion.
/// </summary>
internal sealed class ContentCheckSuggestionEligibility
{
    private readonly bool _writerAvailable;
    private readonly IReadOnlyList<(IReadOnlyList<ContentCheckLocationStep> Path, ContentCheckTarget Target)> _open;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckSuggestionEligibility"/> class.
    /// </summary>
    /// <param name="writerAvailable">Whether a writer can be used now.</param>
    /// <param name="open">The open problems a suggestion can re-check, each with the blocks it sits in.</param>
    internal ContentCheckSuggestionEligibility(
        bool writerAvailable, IReadOnlyList<(IReadOnlyList<ContentCheckLocationStep> Path, ContentCheckTarget Target)> open)
    {
        _writerAvailable = writerAvailable;
        _open = open;
    }

    /// <summary>
    /// Whether one place can get a suggestion: a writer can be used, the field's editor is one a
    /// suggestion supports, and a re-checkable open problem names the field.
    /// </summary>
    /// <param name="editorAlias">The field's property editor alias.</param>
    /// <param name="propertyAlias">The field's property alias.</param>
    /// <param name="variesByCulture">Whether the field's property varies by culture.</param>
    /// <param name="targetCulture">The culture the place was reported for, or null.</param>
    /// <param name="fieldSegment">The field's segment, or null when it has none.</param>
    /// <param name="fieldPath">The blocks leading to the field, outermost first.</param>
    /// <returns>True when the place can get a suggestion.</returns>
    public bool CanSuggest(
        string? editorAlias,
        string propertyAlias,
        bool variesByCulture,
        string? targetCulture,
        string? fieldSegment,
        IReadOnlyList<ContentCheckLocationStep> fieldPath)
        => _writerAvailable
            && ContentCheckFieldLocator.IsSupportedEditor(editorAlias)
            && ContentCheckSuggestibility.HasTheCultureItNeeds(variesByCulture, targetCulture)
            && _open.Any(o => ContentCheckLocations.NamesField(
                propertyAlias, variesByCulture ? targetCulture : null, fieldSegment, fieldPath, o.Path, o.Target));
}
