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

    /// <summary>
    /// Copies the result with a different status, message, fixer and targets.
    /// </summary>
    /// <param name="status">The new status.</param>
    /// <param name="message">The new technical message.</param>
    /// <param name="fixer">The new fixer.</param>
    /// <param name="targets">The new targets.</param>
    /// <returns>The copy; alias, name and instruction carry over.</returns>
    internal ContentCheckCriterionResult With(
        ContentCheckStatus status,
        string message,
        ContentCheckFixer? fixer,
        IReadOnlyList<ContentCheckTarget> targets)
        => new()
        {
            Alias = Alias,
            Name = Name,
            Status = status,
            Message = message,
            Instruction = Instruction,
            Fixer = fixer,
            Targets = targets,
        };
}
