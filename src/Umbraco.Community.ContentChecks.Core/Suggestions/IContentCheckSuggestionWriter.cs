using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// Writes a new value for a field. The only seam between suggestions and an AI provider.
/// </summary>
internal interface IContentCheckSuggestionWriter
{
    /// <summary>
    /// Finds out whether the writer can be used now, for example because a chat profile exists.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>True when <see cref="WriteAsync"/> can be called.</returns>
    Task<bool> IsAvailableAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes a new value for a field.
    /// </summary>
    /// <param name="request">What to fix, and what the writer may know.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The value, or a refusal that says what the writer needs, or a failure.</returns>
    Task<ContentCheckSuggestionWriteResult> WriteAsync(
        ContentCheckSuggestionWriteRequest request, CancellationToken cancellationToken);

    /// <summary>
    /// Puts a value into a field on the page, or inside the blocks leading to it.
    /// </summary>
    /// <param name="page">The saved page.</param>
    /// <param name="rootValue">The value of the page's top-level property, or null when it has none.</param>
    /// <param name="path">The blocks leading to the field, outermost first. Empty when the field is on the page.</param>
    /// <param name="fieldAlias">The field's property alias.</param>
    /// <param name="editorAlias">The alias of the field's property editor, which says how the value is stored.</param>
    /// <param name="value">The value to put there, in the field's stored form.</param>
    /// <param name="culture">The culture being edited, or null when invariant.</param>
    /// <param name="segment">The segment being edited, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The new value of the page's top-level property, or null when the value could not be placed.</returns>
    Task<string?> PlaceAsync(
        IContent page,
        string? rootValue,
        IReadOnlyList<ContentCheckLocationStep> path,
        string fieldAlias,
        string editorAlias,
        string value,
        string? culture,
        string? segment,
        CancellationToken cancellationToken);
}
