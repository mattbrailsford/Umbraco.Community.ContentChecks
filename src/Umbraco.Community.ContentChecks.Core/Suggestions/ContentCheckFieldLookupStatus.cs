namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// How a <see cref="ContentCheckFieldLocator"/> lookup ended.
/// </summary>
internal enum ContentCheckFieldLookupStatus
{
    /// <summary>The field is in the value and its editor is one a suggestion can be written for.</summary>
    Found,

    /// <summary>The path, or the field, isn't in the value.</summary>
    NotFound,

    /// <summary>The field is there, but its editor isn't Textbox, Textarea or Rich Text.</summary>
    Unsupported,
}
