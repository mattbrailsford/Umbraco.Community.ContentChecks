using Umbraco.Cms.Core.Mapping;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Models;
using Umbraco.Community.ContentChecks.Web.Summary;

namespace Umbraco.Community.ContentChecks.Web.Api.Management.CheckSummary.Mapping;

/// <summary>
/// Map definitions for check summary models. One-way only: the summary is built, never saved back.
/// </summary>
public class CheckSummaryMapDefinition : IMapDefinition
{
    /// <inheritdoc />
    public void DefineMaps(IUmbracoMapper mapper)
    {
        mapper.Define<Web.Summary.CheckSummary, CheckSummaryResponseModel>(
            (_, _) => new CheckSummaryResponseModel(), MapSummary);
        mapper.Define<CheckSummaryRow, CheckSummaryItemResponseModel>(
            (_, _) => new CheckSummaryItemResponseModel(), MapRow);
        mapper.Define<CheckSummaryPlace, CheckSummaryPlaceResponseModel>(
            (_, _) => new CheckSummaryPlaceResponseModel(), MapPlace);
        mapper.Define<CheckSummaryPathStep, CheckSummaryPathStepResponseModel>(
            (_, _) => new CheckSummaryPathStepResponseModel(), MapPathStep);
    }

    // Umbraco.Code.MapAll
    private static void MapSummary(Web.Summary.CheckSummary source, CheckSummaryResponseModel target, MapperContext context)
    {
        target.State = source.State;
        target.CheckedAtUtc = source.CheckedAtUtc;
        target.IsStale = source.IsStale;
        target.MustFix = context.MapEnumerable<CheckSummaryRow, CheckSummaryItemResponseModel>(source.MustFix);
        target.Suggestions = context.MapEnumerable<CheckSummaryRow, CheckSummaryItemResponseModel>(source.Suggestions);
        target.PassedCount = source.PassedCount;
        target.NotEvaluatedCount = source.NotEvaluatedCount;
        target.SkippedCount = source.SkippedCount;
        target.SkippedMandatoryCount = source.SkippedMandatoryCount;
        target.BlocksPublish = source.BlocksPublish;
        target.BlocksPublishFromSkipped = source.BlocksPublishFromSkipped;
        target.BlocksPublishFromNotEvaluated = source.BlocksPublishFromNotEvaluated;
        target.TotalCount = source.TotalCount;
        target.CanRun = false; // Depends on the user, so the controller sets it.
    }

    // Umbraco.Code.MapAll
    private static void MapRow(CheckSummaryRow source, CheckSummaryItemResponseModel target, MapperContext context)
    {
        target.Key = source.Key;
        target.CheckKey = source.CheckKey;
        target.CheckTypeAlias = source.CheckTypeAlias;
        target.Instruction = source.Instruction;
        target.Guidance = source.Guidance;
        target.Where = source.Where;
        target.Places = context.MapEnumerable<CheckSummaryPlace, CheckSummaryPlaceResponseModel>(source.Places);
        target.IsWholePage = source.IsWholePage;
        target.NamesBlock = source.NamesBlock;
    }

    // Umbraco.Code.MapAll
    private static void MapPlace(CheckSummaryPlace source, CheckSummaryPlaceResponseModel target, MapperContext context)
    {
        target.PropertyAlias = source.PropertyAlias;
        target.Culture = source.Culture;
        target.Segment = source.Segment;
        target.CanSuggest = source.CanSuggest;
        target.TabAlias = source.TabAlias;
        target.TabName = source.TabName;
        target.FieldName = source.FieldName;
        target.Path = context.MapEnumerable<CheckSummaryPathStep, CheckSummaryPathStepResponseModel>(source.Path);
        target.Advice = source.Advice;
        target.Quote = source.Quote;
        target.Element = source.Element is null
            ? null
            : new CheckSummaryPlaceElementResponseModel { Locator = source.Element.Locator, Snippet = source.Element.Snippet };
    }

    // Umbraco.Code.MapAll
    private static void MapPathStep(CheckSummaryPathStep source, CheckSummaryPathStepResponseModel target, MapperContext context)
    {
        target.PropertyAlias = source.PropertyAlias;
        target.ElementKey = source.ElementKey;
        target.PropertyName = source.PropertyName;
        target.LabelTemplate = source.LabelTemplate;
        target.FallbackLabel = source.FallbackLabel;
    }
}
