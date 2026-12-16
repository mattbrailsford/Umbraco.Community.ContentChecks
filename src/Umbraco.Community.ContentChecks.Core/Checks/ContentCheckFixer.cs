namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Who can fix a problem a criterion found. Stored as a number in saved results, so the values
/// are fixed.
/// </summary>
public enum ContentCheckFixer
{
    /// <summary>
    /// An editor can fix it by changing the content.
    /// </summary>
    Editor = 0,

    /// <summary>
    /// Only a change to the template can fix it. Never reaches a stored result.
    /// </summary>
    Template = 1,

    /// <summary>
    /// Either an editor or a template change can fix it.
    /// </summary>
    Both = 2,
}
