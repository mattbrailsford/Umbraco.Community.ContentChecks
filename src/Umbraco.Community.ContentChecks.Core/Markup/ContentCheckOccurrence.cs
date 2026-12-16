using Umbraco.Community.ContentChecks.Core.Fields;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// One thing a field says the page should show: an image URL, a link URL or a heading text, in the
/// same normalised form the rendered element is reduced to.
/// </summary>
/// <param name="Kind">What kind of element it would render as.</param>
/// <param name="Key">The normalised URL or text.</param>
/// <param name="Field">The field it came from; <c>null</c> for the node name.</param>
internal sealed record ContentCheckOccurrence(ContentCheckAttributionKind Kind, string Key, ContentCheckFieldValue? Field);
