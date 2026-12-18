using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Where one rendered element comes from, and how a finding about it is reported.
/// </summary>
internal sealed class ContentCheckElementAttribution
{
    /// <summary>
    /// The note added to a finding about an element that comes from another page.
    /// </summary>
    public const string OtherPageNote = "This comes from another page.";

    /// <summary>
    /// Gets where the element comes from.
    /// </summary>
    public required ContentCheckAttributionOrigin Origin { get; init; }

    /// <summary>
    /// Gets the places to report: one per matching field, or a single element-only target.
    /// </summary>
    public required IReadOnlyList<ContentCheckTarget> Targets { get; init; }

    /// <summary>
    /// Gets who can fix a problem with the element.
    /// </summary>
    public ContentCheckFixer Fixer
        => Origin == ContentCheckAttributionOrigin.Template ? ContentCheckFixer.Template : ContentCheckFixer.Editor;

    /// <summary>
    /// Caps a finding's status: an element from another page never goes above <see cref="ContentCheckStatus.Warn"/>.
    /// </summary>
    /// <param name="status">The status the criterion found.</param>
    /// <returns>The status to report.</returns>
    public ContentCheckStatus CapStatus(ContentCheckStatus status)
        => Origin == ContentCheckAttributionOrigin.OtherPage && status == ContentCheckStatus.Fail
            ? ContentCheckStatus.Warn
            : status;

    /// <summary>
    /// Adds the attribution's note to a finding's message.
    /// </summary>
    /// <param name="message">The message the criterion wrote.</param>
    /// <returns>The message to report.</returns>
    public string AppendNote(string message)
    {
        if (Origin != ContentCheckAttributionOrigin.OtherPage)
        {
            return message;
        }

        return string.IsNullOrWhiteSpace(message) ? OtherPageNote : $"{message} {OtherPageNote}";
    }
}
