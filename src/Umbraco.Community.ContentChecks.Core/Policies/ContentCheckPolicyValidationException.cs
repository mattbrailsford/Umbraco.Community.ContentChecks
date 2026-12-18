namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Thrown by <see cref="IContentCheckPolicyService.SavePolicyAsync"/> when a check's config or an
/// enabled criterion's settings break the rules their fields declare. Nothing is stored.
/// </summary>
public sealed class ContentCheckPolicyValidationException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckPolicyValidationException"/> class.
    /// </summary>
    /// <param name="errors">One readable message per problem, each naming the check and field.</param>
    public ContentCheckPolicyValidationException(IReadOnlyList<string> errors)
        : base(string.Join('\n', errors))
        => Errors = errors;

    /// <summary>
    /// Gets one readable message per problem, each naming the check and field.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }
}
