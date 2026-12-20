namespace Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Models;

/// <summary>
/// How a request for a suggestion ended.
/// </summary>
public enum SuggestFixStatus
{
    /// <summary>A new value was written and it passes.</summary>
    Suggested,

    /// <summary>The AI needs more from the editor before it can write a value.</summary>
    Declined,

    /// <summary>The AI wrote values, but none passed the checks.</summary>
    NoPassingValue,

    /// <summary>The field has no open problems.</summary>
    NothingToFix,

    /// <summary>The field's only open problems are checked after Save.</summary>
    NotReCheckable,
}
