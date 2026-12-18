using Moq;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;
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
    /// The content types the summary reads names from. Knows no content type until a fixture adds one
    /// with <see cref="RootType"/> or <see cref="ElementType"/>.
    /// </summary>
    protected Mock<IContentTypeService> ContentTypeService { get; private set; } = null!;

    /// <summary>
    /// The data types the summary reads block label templates from. Knows none until a fixture adds one
    /// with <see cref="BlockConfiguration"/>.
    /// </summary>
    protected Mock<IDataTypeService> DataTypeService { get; private set; } = null!;

    /// <summary>
    /// The block value reader: answers a block property's raw value with the blocks set by <see cref="BlockValue"/>.
    /// </summary>
    protected Mock<IContentCheckElementSource> BlockSource { get; private set; } = null!;

    /// <summary>
    /// The suggestion writer the summary is given, or null (the AI project isn't installed) until
    /// <see cref="WriterIsAvailable"/> adds one.
    /// </summary>
    internal Mock<IContentCheckSuggestionWriter>? Writer { get; private set; }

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
        ContentTypeService = new Mock<IContentTypeService>();
        DataTypeService = new Mock<IDataTypeService>();
        BlockSource = new Mock<IContentCheckElementSource>();
        BlockSource.SetupGet(b => b.PropertyEditorAlias).Returns("Umbraco.BlockList");
        GuardResolves(ContentCheckResponse.Warn);
    }

    /// <summary>
    /// Makes the document's content type this one. Call it after <see cref="NewDocument"/> and before <see cref="Arrange"/>.
    /// </summary>
    protected void RootType(Mock<IContentType> contentType)
        => ContentTypeService.Setup(s => s.GetAsync(Content.Object.ContentType.Key)).ReturnsAsync(contentType.Object);

    /// <summary>
    /// Makes this an element type the summary can look up by key. Call it after <see cref="NewDocument"/> and before <see cref="Arrange"/>.
    /// </summary>
    protected void ElementType(Mock<IContentType> contentType)
        => ContentTypeService.Setup(s => s.GetAsync(contentType.Object.Key)).ReturnsAsync(contentType.Object);

    /// <summary>
    /// Puts a block property on the document with this raw value, which <see cref="BlockSource"/> reads as
    /// <paramref name="blocks"/>. A nested block property is the same raw value held in an instance's values.
    /// </summary>
    protected void BlockValue(string rawValue, params ContentCheckElementInstance[] blocks)
        => BlockSource.Setup(b => b.GetElementInstances(rawValue)).Returns(blocks);

    /// <summary>
    /// Puts <paramref name="propertyType"/> on the document holding <paramref name="rawValue"/>.
    /// </summary>
    protected void DocumentProperty(Mock<IPropertyType> propertyType, string rawValue)
    {
        Content.SetupGet(c => c.Properties).Returns(new PropertyCollection([ContentTestFactory.Property(propertyType.Object)]));
        Content.SetupGetValue(propertyType.Object.Alias, rawValue);
    }

    /// <summary>
    /// Gives a Block List data type this configuration: each block's element type and label template.
    /// </summary>
    protected void BlockConfiguration(Guid dataTypeKey, params (Guid ElementTypeKey, string Label)[] blocks)
    {
        var dataType = new Mock<IDataType>();
        dataType.SetupGet(d => d.ConfigurationData).Returns(new Dictionary<string, object>
        {
            ["blocks"] = blocks
                .Select(b => new Dictionary<string, object> { ["contentElementTypeKey"] = b.ElementTypeKey, ["label"] = b.Label })
                .ToList(),
        });
        DataTypeService.Setup(s => s.GetAsync(dataTypeKey)).ReturnsAsync(dataType.Object);
    }

    /// <summary>
    /// Gives the summary a suggestion writer that says whether a chat profile is found. Call it after
    /// <see cref="NewDocument"/> and before <see cref="Arrange"/>.
    /// </summary>
    protected void WriterIsAvailable(bool profileFound = true)
    {
        Writer = new Mock<IContentCheckSuggestionWriter>();
        Writer.Setup(w => w.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(profileFound);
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
        Summary = new ContentCheckSummaryBuilder(
                ResultService.Object,
                ResolutionService.Object,
                GuardService.Object,
                ContentTypeService.Object,
                DataTypeService.Object,
                new ContentCheckElementSourceCollection(() => [BlockSource.Object]),
                new ContentCheckSuggestibility(Writer?.Object))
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
        string? message = null,
        string? instruction = null,
        string? guidance = null,
        ContentCheckNotEvaluatedReason? notEvaluatedReason = null,
        IReadOnlyList<ContentCheckCriterionResult>? criteria = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => SummaryTestData.Stored(
            ContentKey,
            check,
            status,
            path,
            propertyAlias,
            message,
            CurrentStamp,
            instruction: instruction,
            guidance: guidance,
            notEvaluatedReason: notEvaluatedReason,
            criteria: criteria,
            targets: targets);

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
