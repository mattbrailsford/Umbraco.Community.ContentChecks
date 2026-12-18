namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// The two messages sent to the model for one suggestion.
/// </summary>
/// <param name="SystemMessage">The standing instructions.</param>
/// <param name="UserMessage">The page, the field, its problems and its limits.</param>
internal sealed record SuggestionPrompt(string SystemMessage, string UserMessage);
