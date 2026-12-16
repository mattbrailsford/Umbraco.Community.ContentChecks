using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Community.ContentChecks.Core.Fields;

/// <summary>
/// Makes the element type lookup <see cref="ContentCheckFieldReader"/> asks for. Each lookup keeps what
/// it has loaded, so a page with many blocks of one type loads that type once. Make one per run and drop it after.
/// </summary>
internal static class ContentCheckElementTypeLookup
{
    /// <summary>
    /// Creates a caching lookup of element types by key.
    /// </summary>
    /// <param name="contentTypeService">Loads an element type the first time it is asked for.</param>
    /// <returns>The lookup; returns <c>null</c> for a type that can't be loaded.</returns>
    public static Func<Guid, IContentTypeComposition?> Create(IContentTypeService contentTypeService)
    {
        var elementTypes = new Dictionary<Guid, IContentTypeComposition?>();
        return key =>
        {
            if (!elementTypes.TryGetValue(key, out var type))
            {
                type = contentTypeService.Get(key);
                elementTypes[key] = type;
            }

            return type;
        };
    }
}
