using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;

/// <summary>
/// One document or media item a property points at, with what is known about the target and
/// where in the content the pointer is.
/// </summary>
internal sealed class LinkTargetItem
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LinkTargetItem"/> class.
    /// </summary>
    /// <param name="field">The property value the link was found in.</param>
    /// <param name="link">The link; a document or media one.</param>
    /// <param name="state">What the target looks like now.</param>
    /// <param name="culture">The run's culture.</param>
    /// <param name="segment">The run's segment.</param>
    public LinkTargetItem(
        ContentCheckFieldValue field,
        ContentCheckLinkReference link,
        LinkTargetState state,
        string? culture,
        string? segment)
    {
        PropertyAlias = field.Alias;
        Path = field.Path;
        Kind = link.Kind;
        Key = link.Key ?? Guid.Empty;
        State = state;
        Culture = culture;
        Segment = segment;
    }

    /// <summary>
    /// Gets the alias of the property the link is in.
    /// </summary>
    public string PropertyAlias { get; }

    /// <summary>
    /// Gets the blocks the property was found through, root first; empty on the item's own property.
    /// </summary>
    public IReadOnlyList<ContentCheckLocationStep> Path { get; }

    /// <summary>
    /// Gets what the link points at.
    /// </summary>
    public ContentCheckLinkKind Kind { get; }

    /// <summary>
    /// Gets the key of the target.
    /// </summary>
    public Guid Key { get; }

    /// <summary>
    /// Gets what the target looks like now.
    /// </summary>
    public LinkTargetState State { get; }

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
    /// <returns>The target.</returns>
    public ContentCheckTarget ToTarget() => new()
    {
        PropertyAlias = PropertyAlias,
        Culture = Culture,
        Segment = Segment,
        Path = Path.Count == 0 ? null : Path,
    };
}

/// <summary>
/// What a link target looks like at the time of the run.
/// </summary>
internal enum LinkTargetState
{
    /// <summary>The target exists, is not in the recycle bin, and (for a document) is published or scheduled to be.</summary>
    Fine,

    /// <summary>The target no longer exists.</summary>
    Missing,

    /// <summary>The target is in the recycle bin.</summary>
    Trashed,

    /// <summary>The target is a document that is not published in the run's culture and has no release scheduled.</summary>
    Unpublished,
}
