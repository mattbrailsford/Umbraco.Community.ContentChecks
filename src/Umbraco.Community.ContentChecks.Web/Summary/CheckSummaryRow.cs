namespace Umbraco.Community.ContentChecks.Web.Summary;

/// <summary>
/// One row in the summary's Must fix or Suggestions list: one stored result, not merged with any other.
/// </summary>
internal sealed class CheckSummaryRow
{
    /// <summary>
    /// Gets the row's stable key. Today it is the check's key.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the key of the check that produced the result.
    /// </summary>
    public required Guid CheckKey { get; init; }

    /// <summary>
    /// Gets the alias of the check type that produced the result.
    /// </summary>
    public required string CheckTypeAlias { get; init; }
}
