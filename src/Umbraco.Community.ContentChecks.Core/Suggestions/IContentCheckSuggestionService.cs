using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Suggests a new value for a field that fails its checks, and proves the value passes them.
/// </summary>
internal interface IContentCheckSuggestionService
{
    /// <summary>
    /// Suggests a value for one field.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="fieldAlias">The field's property alias, on the page itself or on the last block in the path.</param>
    /// <param name="path">The blocks leading to the field, outermost first. Empty when the field is on the page.</param>
    /// <param name="topLevelValue">The value of the page's top-level property: the saved one, or one being tried.
    /// With an empty path, the value of the field itself.</param>
    /// <param name="culture">The culture asked for, or null.</param>
    /// <param name="segment">The segment asked for, or null.</param>
    /// <param name="earlierSuggestions">Values already suggested and not wanted.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>Success with how the request ended and the value when one passes, or a failure status.
    /// When the writer failed, the attempt's outcome carries its failure category.</returns>
    Task<Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus>> SuggestAsync(
        IContent page,
        string fieldAlias,
        IReadOnlyList<ContentCheckLocationStep> path,
        string? topLevelValue,
        string? culture,
        string? segment,
        IReadOnlyList<string> earlierSuggestions,
        CancellationToken cancellationToken);
}
