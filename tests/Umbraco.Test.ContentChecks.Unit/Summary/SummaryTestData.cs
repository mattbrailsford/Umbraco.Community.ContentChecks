using Moq;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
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

    public static ContentCheckLocationStep Step(string propertyAlias, int index = 1)
        => new() { PropertyAlias = propertyAlias, ElementKey = Guid.NewGuid(), Index = index };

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
        DateTime? ranAtUtc = null)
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
                Targets = propertyAlias is null ? null : [new ContentCheckTarget { PropertyAlias = propertyAlias }],
            },
        };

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
