namespace Umbraco.Community.ContentChecks.Core.PhraseLists;

/// <summary>
/// Settings for phrase lists, bound to <c>ContentChecks:PhraseLists</c>.
/// </summary>
internal sealed class ContentCheckPhraseListOptions
{
    /// <summary>
    /// The configuration section the options bind to.
    /// </summary>
    public const string SectionName = "ContentChecks:PhraseLists";

    /// <summary>
    /// Gets or sets the folder holding the site's <c>&lt;culture&gt;.json</c> files, relative to the content root.
    /// A missing folder is fine.
    /// </summary>
    public string Path { get; set; } = "config/content-checks";
}
