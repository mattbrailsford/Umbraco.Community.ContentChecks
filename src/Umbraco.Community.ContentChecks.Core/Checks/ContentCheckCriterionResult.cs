namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// The outcome of one criterion of a topic check, such as "Alt present" for the Images check.
/// </summary>
public sealed class ContentCheckCriterionResult
{
    /// <summary>
    /// The criterion's alias, unique within its check, such as <c>alt-present</c>.
    /// </summary>
    public required string Alias { get; init; }

    /// <summary>
    /// The criterion's display name, such as "Alt present".
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The criterion's outcome.
    /// </summary>
    public required ContentCheckStatus Status { get; init; }

    /// <summary>
    /// The technical line, shown under "Show details".
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// A plain-words line telling an editor what to do. <c>null</c> when there is nothing to add.
    /// </summary>
    public string? Instruction { get; init; }

    /// <summary>
    /// Who can fix what this criterion found. <c>null</c> means the criterion's declared fixer applies;
    /// a topic check fills it in before the result is stored.
    /// </summary>
    public ContentCheckFixer? Fixer { get; init; }

    /// <summary>
    /// Where the problems are. Empty when the criterion passed or applies to the whole item.
    /// </summary>
    public IReadOnlyList<ContentCheckTarget> Targets { get; init; } = [];
}
