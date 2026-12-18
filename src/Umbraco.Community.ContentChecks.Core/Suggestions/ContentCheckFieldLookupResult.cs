namespace Umbraco.Community.ContentChecks.Core.Suggestions;

/// <summary>
/// The answer to "where is this field": the field, or why there isn't one.
/// </summary>
internal sealed class ContentCheckFieldLookupResult
{
    private ContentCheckFieldLookupResult(ContentCheckFieldLookupStatus status, ContentCheckLocatedField? field)
    {
        Status = status;
        Field = field;
    }

    /// <summary>
    /// Gets how the lookup ended.
    /// </summary>
    public ContentCheckFieldLookupStatus Status { get; }

    /// <summary>
    /// Gets the field. Set only when <see cref="Status"/> is <see cref="ContentCheckFieldLookupStatus.Found"/>.
    /// </summary>
    public ContentCheckLocatedField? Field { get; }

    /// <summary>
    /// Builds a found result.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns>The result.</returns>
    public static ContentCheckFieldLookupResult Found(ContentCheckLocatedField field)
        => new(ContentCheckFieldLookupStatus.Found, field);

    /// <summary>
    /// Gets the result for a path or field that isn't in the value.
    /// </summary>
    public static ContentCheckFieldLookupResult NotFound { get; } = new(ContentCheckFieldLookupStatus.NotFound, null);

    /// <summary>
    /// Gets the result for a field whose editor isn't supported.
    /// </summary>
    public static ContentCheckFieldLookupResult Unsupported { get; } = new(ContentCheckFieldLookupStatus.Unsupported, null);
}
