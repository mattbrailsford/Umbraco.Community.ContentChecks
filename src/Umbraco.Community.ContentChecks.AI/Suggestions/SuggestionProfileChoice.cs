namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// Which chat profile writes suggestions: none can be found, Umbraco.AI's default one, or a named one.
/// </summary>
internal readonly record struct SuggestionProfileChoice
{
    private SuggestionProfileChoice(bool isAvailable, string? alias)
    {
        IsAvailable = isAvailable;
        Alias = alias;
    }

    /// <summary>
    /// Gets a choice for when no chat profile can be found, so suggestions are off.
    /// </summary>
    public static SuggestionProfileChoice Unavailable { get; } = new(false, null);

    /// <summary>
    /// Gets a choice for Umbraco.AI's default chat profile: the call is made without naming a profile.
    /// </summary>
    public static SuggestionProfileChoice Default { get; } = new(true, null);

    /// <summary>
    /// Gets a value indicating whether a chat profile can be used.
    /// </summary>
    public bool IsAvailable { get; }

    /// <summary>
    /// Gets the alias of the named profile, or null when the default profile is used or none is available.
    /// </summary>
    public string? Alias { get; }

    /// <summary>
    /// A choice of one named chat profile.
    /// </summary>
    /// <param name="alias">The profile's alias.</param>
    /// <returns>The choice.</returns>
    public static SuggestionProfileChoice Named(string alias) => new(true, alias);
}
