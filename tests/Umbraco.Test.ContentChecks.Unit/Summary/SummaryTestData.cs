using Moq;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Tests.Unit.Checks;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// Shared arrange for the check summary specs: a document, its live resolved checks, and its stored
/// results, built from the real Core types the summary builder will read. Each spec states only the
/// handful of values it cares about.
/// </summary>
internal static class SummaryTestData
{
    public static readonly DateTime RanAtUtc = new(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);

    public static readonly DateTime SavedAtUtc = new(2026, 12, 14, 9, 0, 0, DateTimeKind.Utc);

    public static Mock<IContent> Content(Guid contentKey)
    {
        var content = ContentTestFactory.Content(Guid.NewGuid(), key: contentKey);
        content.SetupGet(c => c.UpdateDate).Returns(SavedAtUtc);
        return content;
    }

    public static InMemoryContentCheckSnapshot RootSnapshot(Guid contentKey, string? title = "Home")
        => new InMemoryContentCheckSnapshot(contentKey, "page").SetValue("title", title);

    public static ResolvedContentCheck Check(
        RequirementLevel level = RequirementLevel.Recommended,
        string? name = null,
        ContentCheckNotEvaluatedPolicy notEvaluatedPolicy = ContentCheckNotEvaluatedPolicy.FailOpen,
        IContentCheck? check = null)
        => new()
        {
            CheckKey = Guid.NewGuid(),
            CheckType = check ?? new FakeContentCheck(
                "fake-check",
                ContentCheckCost.Free,
                ContentCheckKind.Deterministic,
                _ => throw new InvalidOperationException("The summary never runs a check.")),
            Name = name,
            Config = new ContentCheckConfig(),
            RequirementLevel = level,
            NotEvaluatedPolicy = notEvaluatedPolicy,
        };

    public static RequiredPropertyCheck RequiredPropertyCheck()
        => new(new ContentCheckInfrastructure(new ContentCheckConfigSchemaBuilder(), new ContentCheckConfigResolver()));

    public static ContentCheckLocationStep Step(string propertyAlias, int index = 1, Guid? elementKey = null)
        => new() { PropertyAlias = propertyAlias, ElementKey = elementKey ?? Guid.NewGuid(), Index = index };

    /// <summary>
    /// A block of <paramref name="elementType"/> as the document's block value holds it, with these
    /// property values (alias, raw value, editor alias).
    /// </summary>
    public static ContentCheckElementInstance Instance(
        Mock<IContentType> elementType,
        Guid key,
        params (string Alias, object? Value, string EditorAlias)[] values)
        => new()
        {
            Key = key,
            ContentTypeKey = elementType.Object.Key,
            ContentTypeAlias = "element",
            Values = values
                .Select(v => new ContentCheckElementPropertyValue { Alias = v.Alias, Value = v.Value, PropertyEditorAlias = v.EditorAlias })
                .ToList(),
        };

    public static ContentCheckResolvedTarget Target(
        IContentCheckSnapshot snapshot,
        IReadOnlyList<ContentCheckLocationStep> path,
        params ResolvedContentCheck[] checks)
        => new()
        {
            Snapshot = snapshot,
            Path = path,
            PolicyMatches =
            [
                new ContentCheckResolvedPolicyMatch
                {
                    Policy = new ContentCheckPolicy { Alias = "page-checks", Name = "Page checks", ContentTypeKey = Guid.NewGuid() },
                    Provenance = ContentCheckEffectiveCheckProvenance.Direct,
                    Checks = checks,
                },
            ],
        };

    public static ContentCheckStoredResult Stored(
        Guid contentKey,
        ResolvedContentCheck check,
        ContentCheckStatus status,
        IReadOnlyList<ContentCheckLocationStep>? path = null,
        string? propertyAlias = "title",
        string? message = null,
        string? contentStamp = null,
        DateTime? ranAtUtc = null,
        string? instruction = null,
        string? guidance = null,
        ContentCheckNotEvaluatedReason? notEvaluatedReason = null,
        IReadOnlyList<ContentCheckCriterionResult>? criteria = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => new()
        {
            ContentKey = contentKey,
            ContentStamp = contentStamp,
            Path = path ?? [],
            CheckTypeAlias = check.CheckType.Alias,
            CheckKey = check.CheckKey,
            RanAtUtc = ranAtUtc ?? RanAtUtc,
            Result = new ContentCheckResult
            {
                Status = status,
                Message = message ?? $"{status} on '{propertyAlias}'.",
                Instruction = instruction,
                Guidance = guidance,
                NotEvaluatedReason = notEvaluatedReason,
                Targets = targets ?? (propertyAlias is null ? null : [new ContentCheckTarget { PropertyAlias = propertyAlias }]),
                Criteria = criteria,
            },
        };

    public static Mock<IPropertyType> NamedPropertyType(
        string alias, string name, string editorAlias = "Umbraco.TextBox", Guid dataTypeKey = default)
    {
        var propertyType = ContentTestFactory.PropertyType(alias, editorAlias, dataTypeKey);
        propertyType.SetupGet(p => p.Name).Returns(name);
        return propertyType;
    }

    /// <summary>
    /// A content type with these property types, optionally grouped on tabs: each tab is its alias, its
    /// name and the aliases of the property types it holds.
    /// </summary>
    public static Mock<IContentType> NamedContentType(
        string name,
        IEnumerable<Mock<IPropertyType>> propertyTypes,
        params (string Alias, string Name, string[] PropertyAliases)[] tabs)
    {
        var types = propertyTypes.ToList();
        var contentType = ContentTestFactory.ContentType(Guid.NewGuid(), propertyTypes: types.Select(t => t.Object));
        contentType.SetupGet(t => t.Name).Returns(name);
        contentType.SetupGet(t => t.CompositionPropertyGroups).Returns(tabs
            .Select((tab, position) => new PropertyGroup(new PropertyTypeCollection(
                true, types.Where(t => tab.PropertyAliases.Contains(t.Object.Alias)).Select(t => t.Object)))
            {
                Alias = tab.Alias,
                Type = PropertyGroupType.Tab,
                Name = tab.Name,
                SortOrder = position,
            })
            .ToList());
        return contentType;
    }

    public static Mock<IContentCheckResolutionService> ResolutionServiceReturning(params ContentCheckResolvedTarget[] targets)
    {
        var mock = new Mock<IContentCheckResolutionService>();
        mock
            .Setup(s => s.ResolveAsync(It.IsAny<IContent>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(targets);
        return mock;
    }

    public static Mock<IContentCheckResultService> ResultServiceReturning(params ContentCheckStoredResult[] results)
    {
        var mock = new Mock<IContentCheckResultService>();
        mock
            .Setup(s => s.GetByContentKeyAsync(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(results);
        return mock;
    }
}
