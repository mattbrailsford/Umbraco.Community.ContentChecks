namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// Which of the three states a page's check summary is in.
/// </summary>
internal enum CheckSummaryState
{
    /// <summary>
    /// No policy resolves any check for the document.
    /// </summary>
    NoChecks,

    /// <summary>
    /// Checks resolve for the document, but none has a stored result.
    /// </summary>
    NeverChecked,

    /// <summary>
    /// Checks resolve and at least one has a stored result.
    /// </summary>
    Checked,
}
