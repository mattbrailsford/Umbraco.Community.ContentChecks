using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;

/// <summary>
/// The text of one Text String, Textarea or Rich Text property (Rich Text without its markup),
/// and where in the content it is.
/// </summary>
internal sealed class TextItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TextItem"/> class.
    /// </summary>
    /// <param name="field">The property value the text was read from.</param>
    /// <param name="text">The text.</param>
    /// <param name="culture">The run's culture.</param>
    /// <param name="segment">The run's segment.</param>
    public TextItem(ContentCheckFieldValue field, string text, string? culture, string? segment)
    {
        PropertyAlias = field.Alias;
        Path = field.Path;
        Text = text;
        Culture = culture;
        Segment = segment;
    }

    /// <summary>
    /// Gets the alias of the property the text is in.
    /// </summary>
    public string PropertyAlias { get; }

    /// <summary>
    /// Gets the blocks the property was found through, root first; empty on the item's own property.
    /// </summary>
    public IReadOnlyList<ContentCheckLocationStep> Path { get; }

    /// <summary>
    /// Gets the text.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the run's culture.
    /// </summary>
    public string? Culture { get; }

    /// <summary>
    /// Gets the run's segment.
    /// </summary>
    public string? Segment { get; }

    /// <summary>
    /// Builds the target a finding points at: the property, and the block it is in.
    /// </summary>
    /// <param name="quote">A short plain-text line naming the text found, if any.</param>
    /// <returns>The target.</returns>
    public ContentCheckTarget ToTarget(string? quote = null) => new()
    {
        Quote = quote,
        PropertyAlias = PropertyAlias,
        Culture = Culture,
        Segment = Segment,
        Path = Path.Count == 0 ? null : Path,
    };
}
