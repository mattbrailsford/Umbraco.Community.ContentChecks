using Moq;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// Base for one summary scenario: a document, the collaborators the summary builder reads, and the
/// summary it returns. Each <c>Given...</c> fixture arranges its own targets and results in its
/// <c>[SetUp]</c> through <see cref="Arrange"/>.
/// </summary>
/// <remarks>
/// <see cref="Arrange"/> also acts: it builds the summary, so a fixture that needs the guard to answer
/// something other than <see cref="ContentCheckResponse.Warn"/> calls <see cref="GuardResolves"/> after
/// <see cref="NewDocument"/> and before <see cref="Arrange"/>.
/// </remarks>
public abstract class SummaryScenario
{
    protected Guid ContentKey { get; private set; }

    /// <summary>
    /// The document's root snapshot as it is saved right now.
    /// </summary>
    protected InMemoryContentCheckSnapshot Root { get; private set; } = null!;

    /// <summary>
    /// The stamp of the document as it is saved right now, taken from <see cref="Content"/> the way the
    /// summary takes it.
    /// </summary>
    protected string? CurrentStamp => new ContentCheckSnapshot(Content.Object).ContentStamp;

    protected Mock<IContent> Content { get; private set; } = null!;

    protected Mock<IContentCheckResolutionService> ResolutionService { get; private set; } = null!;

    protected Mock<IContentCheckResultService> ResultService { get; private set; } = null!;

    /// <summary>
    /// The guard the summary asks whether a not-evaluated fail-closed check blocks the current user.
    /// Answers <see cref="ContentCheckResponse.Warn"/> until <see cref="GuardResolves"/> says otherwise.
    /// </summary>
    protected Mock<IGuardResolutionService> GuardService { get; private set; } = null!;

    /// <summary>
    /// The summary <see cref="Arrange"/> built.
    /// </summary>
    internal CheckSummary Summary { get; private set; } = null!;

    protected void NewDocument(string? title = "Home")
    {
        ContentKey = Guid.NewGuid();
        Root = SummaryTestData.RootSnapshot(ContentKey, title);
        Content = SummaryTestData.Content(ContentKey);
        GuardService = new Mock<IGuardResolutionService>();
        GuardResolves(ContentCheckResponse.Warn);
    }

    /// <summary>
    /// Makes the guard answer <paramref name="response"/> for every level and user. Call it after
    /// <see cref="NewDocument"/> and before <see cref="Arrange"/>, which builds the summary.
    /// </summary>
    protected void GuardResolves(ContentCheckResponse response)
        => GuardService
            .Setup(g => g.ResolveResponseAsync(It.IsAny<IContent>(), It.IsAny<RequirementLevel>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(response);

    protected void Arrange(IReadOnlyList<ContentCheckResolvedTarget> targets, params ContentCheckStoredResult[] results)
    {
        ResolutionService = SummaryTestData.ResolutionServiceReturning([.. targets]);
        ResultService = SummaryTestData.ResultServiceReturning(results);

        // Sync over async: [SetUp] methods across all the summary fixtures call this synchronously.
        Summary = new ContentCheckSummaryBuilder(ResultService.Object, ResolutionService.Object, GuardService.Object)
            .BuildAsync(Content.Object, culture: null, segment: null, currentUserKey: null, CancellationToken.None)
            .GetAwaiter()
            .GetResult();
    }

    /// <summary>
    /// A stored result from a run of the document exactly as it is saved now, so it isn't stale.
    /// </summary>
    protected ContentCheckStoredResult StoredFor(
        ResolvedContentCheck check,
        ContentCheckStatus status,
        IReadOnlyList<ContentCheckLocationStep>? path = null,
        string? propertyAlias = "title",
        string? message = null)
        => SummaryTestData.Stored(ContentKey, check, status, path, propertyAlias, message, CurrentStamp);

    /// <summary>
    /// One block at <paramref name="index"/> in <paramref name="propertyAlias"/>, the check resolved
    /// on it, and that check's stored failure on the block's empty "quote" property.
    /// </summary>
    protected (ContentCheckResolvedTarget Target, ContentCheckStoredResult Stored) FailingBlock(
        ResolvedContentCheck check,
        string propertyAlias,
        string elementTypeAlias,
        int index,
        string? label = null,
        string? message = null)
    {
        var step = SummaryTestData.Step(propertyAlias, index);
        var block = new InMemoryContentCheckSnapshot(step.ElementKey, elementTypeAlias)
            .SetValue("label", label)
            .SetValue("quote", null);
        return (SummaryTestData.Target(block, [step], check), StoredFor(check, ContentCheckStatus.Fail, [step], "quote", message));
    }
}
