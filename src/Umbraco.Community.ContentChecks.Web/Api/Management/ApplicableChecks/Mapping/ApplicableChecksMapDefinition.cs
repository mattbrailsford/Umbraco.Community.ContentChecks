using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Api.Management.ApplicableChecks.Models;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.ApplicableChecks.Mapping;

/// <summary>
/// Map definitions for Applicable Checks models. One-way only — <see cref="ContentCheckResolvedTarget"/>
/// is resolution's own internal output; this endpoint only ever reads it.
/// </summary>
public class ApplicableChecksMapDefinition : IMapDefinition
{
    private readonly IContentTypeService _contentTypeService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplicableChecksMapDefinition"/> class.
    /// </summary>
    /// <param name="contentTypeService">Looks up content type names for the mapped targets.</param>
    public ApplicableChecksMapDefinition(IContentTypeService contentTypeService)
    {
        _contentTypeService = contentTypeService;
    }

    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
    {
        mapper.Define<ContentCheckResolvedTarget, ApplicableCheckTargetResponseModel>(
            (_, _) => new ApplicableCheckTargetResponseModel(), MapToResponse);
        mapper.Define<ContentCheckResolvedPolicyMatch, ApplicablePolicyMatchResponseModel>(
            (_, _) => new ApplicablePolicyMatchResponseModel(), MapMatchToResponse);
        mapper.Define<ResolvedContentCheck, ApplicableCheckResponseModel>(
            (_, _) => new ApplicableCheckResponseModel(), MapCheckToResponse);
    }

    // Umbraco.Code.MapAll
    private static void MapToResponse(ContentCheckResolvedTarget source, ApplicableCheckTargetResponseModel target, MapperContext context)
    {
        target.ContentTypeAlias = source.Snapshot.ContentTypeAlias;
        target.Path = source.Path;
        target.PolicyMatches = context.MapEnumerable<ContentCheckResolvedPolicyMatch, ApplicablePolicyMatchResponseModel>(source.PolicyMatches);
    }

    // Umbraco.Code.MapAll
    private void MapMatchToResponse(ContentCheckResolvedPolicyMatch source, ApplicablePolicyMatchResponseModel target, MapperContext context)
    {
        target.PolicyKey = source.Policy.Key;
        target.PolicyAlias = source.Policy.Alias;
        target.PolicyName = source.Policy.Name;
        target.Provenance = source.Provenance;
        target.ContentTypeName = _contentTypeService.Get(source.Policy.ContentTypeKey)?.Name;
        target.Checks = context.MapEnumerable<ResolvedContentCheck, ApplicableCheckResponseModel>(source.Checks);
    }

    // Umbraco.Code.MapAll
    private static void MapCheckToResponse(ResolvedContentCheck source, ApplicableCheckResponseModel target, MapperContext context)
    {
        target.CheckKey = source.CheckKey;
        target.CheckTypeAlias = source.CheckType.Alias;
        target.CheckTypeName = source.CheckType.Name;
        target.CheckName = source.Name;
        target.RequirementLevel = source.RequirementLevel;
    }
}
