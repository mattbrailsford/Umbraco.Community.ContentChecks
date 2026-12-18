namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Where a rendered element comes from.
/// </summary>
internal enum ContentCheckAttributionOrigin
{
    /// <summary>One or more of the page's own fields.</summary>
    Field,

    /// <summary>Inside the content area but matching no field: usually shown from another page.</summary>
    OtherPage,

    /// <summary>The template: matches no field and is not in the content area.</summary>
    Template,
}
