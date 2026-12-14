using Moq;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// Base for one summary scenario: a document, the collaborators the summary builder reads, and the
/// summary it returns. Each <c>Given...</c> fixture arranges its own targets and results in its
/// <c>[SetUp]</c> through <see cref="Arrange"/>.
/// </summary>
/// <remarks>
/// Act, once <c>ContentCheckSummaryBuilder</c> exists (T5), goes at the end of <see cref="Arrange"/>:
/// <code>
/// Summary = await new ContentCheckSummaryBuilder(ResultService.Object, ResolutionService.Object, ...)
///     .BuildAsync(Content.Object, culture: null, segment: null, CancellationToken.None);
/// </code>
/// </remarks>
public abstract class SummaryScenario
{
    protected Guid ContentKey { get; private set; }

    /// <summary>
    /// The document's root snapshot as it is saved right now.
    /// </summary>
    protected InMemoryContentCheckSnapshot Root { get; private set; } = null!;

    protected Mock<IContent> Content { get; private set; } = null!;

    protected Mock<IContentCheckResolutionService> ResolutionService { get; private set; } = null!;

    protected Mock<IContentCheckResultService> ResultService { get; private set; } = null!;

    protected void NewDocument(string? title = "Home")
    {
        ContentKey = Guid.NewGuid();
        Root = SummaryTestData.RootSnapshot(ContentKey, title);
        Content = SummaryTestData.Content(ContentKey);
    }

    protected void Arrange(IReadOnlyList<ContentCheckResolvedTarget> targets, params ContentCheckStoredResult[] results)
    {
        ResolutionService = SummaryTestData.ResolutionServiceReturning([.. targets]);
        ResultService = SummaryTestData.ResultServiceReturning(results);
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
        => SummaryTestData.Stored(ContentKey, check, status, path, propertyAlias, message, Root.ContentStamp);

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
