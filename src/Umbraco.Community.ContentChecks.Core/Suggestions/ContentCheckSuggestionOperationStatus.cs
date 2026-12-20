namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// How a request for a suggestion ended, as far as the operation itself is concerned. The
/// outcome of a successful operation says whether a value was found.
/// </summary>
internal enum ContentCheckSuggestionOperationStatus
{
    /// <summary>The request ran and there is an outcome.</summary>
    Success,

    /// <summary>The path, or the field, isn't on the page.</summary>
    FieldNotFound,

    /// <summary>The field's editor isn't one a suggestion can be written for.</summary>
    FieldUnsupported,

    /// <summary>There is no writer to ask, for example because no chat profile exists.</summary>
    WriterUnavailable,

    /// <summary>The writer failed. The outcome carries the failure category.</summary>
    WriterFailed,
}
