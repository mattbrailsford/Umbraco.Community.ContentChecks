using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// Turns a run's report into the entries the run_content_checks tool returns: names each check
/// (its policy name, else its type's name) and each location (tab, field and block names).
/// </summary>
internal sealed class RunContentChecksEntryMapper
{
    private readonly IContentCheckPolicyService _policyService;
    private readonly ContentCheckCollection _checks;
    private readonly IContentTypeService _contentTypeService;
    private readonly IDataTypeService _dataTypeService;
    private readonly ContentCheckElementSourceCollection _elementSources;

    /// <summary>
    /// Initializes a new instance of the <see cref="RunContentChecksEntryMapper"/> class.
    /// </summary>
    /// <param name="policyService">Reads the policies, for each check's display name.</param>
    /// <param name="checks">The check types, for a check's type name when it has no name of its own.</param>
    /// <param name="contentTypeService">Looks up the tab, field and block names for <c>where</c>.</param>
    /// <param name="dataTypeService">Reads block label templates, for block names.</param>
    /// <param name="elementSources">Reads blocks out of a block property's value, for block names.</param>
    public RunContentChecksEntryMapper(
        IContentCheckPolicyService policyService,
        ContentCheckCollection checks,
        IContentTypeService contentTypeService,
        IDataTypeService dataTypeService,
        ContentCheckElementSourceCollection elementSources)
    {
        _policyService = policyService;
        _checks = checks;
        _contentTypeService = contentTypeService;
        _dataTypeService = dataTypeService;
        _elementSources = elementSources;
    }

    /// <summary>
    /// Maps every entry of a run's report.
    /// </summary>
    /// <param name="content">The checked content.</param>
    /// <param name="report">The run's report.</param>
    /// <param name="culture">The culture of the run.</param>
    /// <param name="segment">The segment of the run.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The entries.</returns>
    public async Task<IReadOnlyList<RunContentChecksEntry>> MapAsync(
        IContent content,
        ContentCheckAggregateReport report,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
    {
        var policies = await _policyService.GetAllPoliciesAsync(cancellationToken);
        var policyCheckNames = policies
            .SelectMany(p => p.Checks)
            .Where(c => !string.IsNullOrWhiteSpace(c.Name))
            .GroupBy(c => c.Key)
            .ToDictionary(g => g.Key, g => g.First().Name!);

        var names = await ContentCheckLocationNames.CreateAsync(_contentTypeService, _dataTypeService, _elementSources, content);
        return await RunContentChecksEntries.MapAsync(
            report,
            (checkKey, alias) => policyCheckNames.TryGetValue(checkKey, out var name)
                ? name
                : _checks.GetByAlias(alias)?.Name ?? alias,
            names,
            culture,
            segment);
    }
}
