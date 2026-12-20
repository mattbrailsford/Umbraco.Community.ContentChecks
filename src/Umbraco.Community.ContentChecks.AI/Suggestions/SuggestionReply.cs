using System.Text.Json.Serialization;

namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// The structured reply the model gives for one suggestion: a value, or a refusal that says what is missing.
/// </summary>
internal sealed class SuggestionReply
{
    /// <summary>
    /// Gets or sets the new value. For Rich Text this is HTML markup. Empty when <see cref="Declined"/> is true.
    /// </summary>
    [JsonPropertyName("value")]
    public string? Value { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the model declined to write a value.
    /// </summary>
    [JsonPropertyName("declined")]
    public bool Declined { get; set; }

    /// <summary>
    /// Gets or sets what is missing, when the model declined.
    /// </summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; set; }
}
