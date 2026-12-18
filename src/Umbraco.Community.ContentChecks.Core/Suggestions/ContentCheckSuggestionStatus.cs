namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// How a request for a suggestion ended.
/// </summary>
internal enum ContentCheckSuggestionStatus
{
    /// <summary>A new value was written and it passes.</summary>
    Suggested,

    /// <summary>The writer needs more from the editor before it can write a value.</summary>
    Declined,

    /// <summary>The writer produced values, but none passed the checks.</summary>
    NoPassingValue,

    /// <summary>The field has no open problems.</summary>
    NothingToFix,

    /// <summary>
    /// The field's only open problems read the saved page's HTML, so a new value can't be checked
    /// before Save. No suggestion is written and no writer is called; the problems are in the outcome's
    /// not-re-checked list. A caller shows no Suggest button for it.
    /// </summary>
    NotReCheckable,
}
