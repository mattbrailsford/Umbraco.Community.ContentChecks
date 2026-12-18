namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// How a <see cref="IContentCheckSuggestionWriter"/> call ended.
/// </summary>
internal enum ContentCheckSuggestionWriteStatus
{
    /// <summary>The writer wrote a value.</summary>
    Written,

    /// <summary>The writer needs more from the editor before it can write a value.</summary>
    Declined,

    /// <summary>The call failed.</summary>
    Failed,
}
