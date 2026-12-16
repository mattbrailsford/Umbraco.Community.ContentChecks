namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// The kind of page element a field value can account for.
/// </summary>
internal enum ContentCheckAttributionKind
{
    /// <summary>An <c>img</c>.</summary>
    Image,

    /// <summary>An <c>a</c>.</summary>
    Link,

    /// <summary>An <c>h1</c> to <c>h6</c>.</summary>
    Heading,
}
