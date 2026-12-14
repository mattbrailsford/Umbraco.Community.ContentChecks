using Umbraco.Cms.Core.Mapping;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Api.Management.Policies.Models;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.Policies.Mapping;

/// <summary>
/// Map definitions for policy models.
/// </summary>
public class PolicyMapDefinition : IMapDefinition
{
    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
    {
        mapper.Define<ContentCheckPolicy, PolicyResponseModel>((_, _) => new PolicyResponseModel(), MapToResponse);
        mapper.Define<ContentCheckPolicyCheck, PolicyCheckModel>((_, _) => new PolicyCheckModel(), MapCheckToResponse);

        mapper.Define<PolicyRequestModel, ContentCheckPolicy>(
            (_, _) => new ContentCheckPolicy { Alias = string.Empty, Name = string.Empty, ContentTypeKey = Guid.Empty },
            MapFromRequest);
        mapper.Define<PolicyCheckModel, ContentCheckPolicyCheck>(
            (_, _) => new ContentCheckPolicyCheck { CheckTypeAlias = string.Empty },
            MapCheckFromRequest);
    }

    // Umbraco.Code.MapAll
    private static void MapToResponse(ContentCheckPolicy source, PolicyResponseModel target, MapperContext context)
    {
        target.Key = source.Key;
        target.Alias = source.Alias;
        target.Name = source.Name;
        target.ContentTypeKey = source.ContentTypeKey;
        target.StartNodeKey = source.StartNodeKey;
        target.ParentFolderKey = source.ParentFolderKey;
        target.Checks = context.MapEnumerable<ContentCheckPolicyCheck, PolicyCheckModel>(source.Checks);
    }

    // Umbraco.Code.MapAll
    private static void MapCheckToResponse(ContentCheckPolicyCheck source, PolicyCheckModel target, MapperContext context)
    {
        target.Key = source.Key;
        target.CheckTypeAlias = source.CheckTypeAlias;
        target.Name = source.Name;
        target.Config = source.Config.Config;
        target.RequirementLevel = source.RequirementLevel;
        target.NotEvaluatedPolicy = source.NotEvaluatedPolicy;
    }

    // Umbraco.Code.MapAll -Key
    private static void MapFromRequest(PolicyRequestModel source, ContentCheckPolicy target, MapperContext context)
    {
        target.Alias = source.Alias;
        target.Name = source.Name;
        target.ContentTypeKey = source.ContentTypeKey;
        target.StartNodeKey = source.StartNodeKey;
        target.ParentFolderKey = source.ParentFolderKey;
        target.Checks = context.MapEnumerable<PolicyCheckModel, ContentCheckPolicyCheck>(source.Checks);
    }

    // Umbraco.Code.MapAll
    private static void MapCheckFromRequest(PolicyCheckModel source, ContentCheckPolicyCheck target, MapperContext context)
    {
        // An empty key means the client is submitting a brand new check -- generate its durable
        // identity here rather than trusting a client-supplied one, but preserve whatever key an
        // existing check already carries so it stays matched to its past results across edits.
        target.Key = source.Key == Guid.Empty ? Guid.NewGuid() : source.Key;
        target.CheckTypeAlias = source.CheckTypeAlias;
        target.Name = source.Name;
        target.Config = new() { Config = source.Config };
        target.RequirementLevel = source.RequirementLevel;
        target.NotEvaluatedPolicy = source.NotEvaluatedPolicy;
    }
}
