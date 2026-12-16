using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Tools;
using Umbraco.AI.Core.Tools.Umbraco;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.AI.Tools;
using Umbraco.Community.ContentChecks.Core;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Tools;

[TestFixture]
public class AgentToolAuthorizationTests
{
    private static readonly Guid _contentKey = Guid.NewGuid();

    private Mock<IUmbracoWriteAuthorizer> _authorizer = null!;
    private Mock<IContentService> _contentService = null!;
    private Mock<IContentCheckEvaluationService> _evaluation = null!;
    private Mock<IContentCheckAgentRoundTracker> _tracker = null!;
    private Mock<IContentCheckPolicyService> _policies = null!;

    [SetUp]
    public void SetUp()
    {
        _authorizer = new Mock<IUmbracoWriteAuthorizer>();
        _contentService = new Mock<IContentService>();
        _evaluation = new Mock<IContentCheckEvaluationService>();
        _tracker = new Mock<IContentCheckAgentRoundTracker>();
        _policies = new Mock<IContentCheckPolicyService>();
        _policies.Setup(p => p.GetAllPoliciesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private IAITool RunTool() => new RunContentChecksTool(
        _authorizer.Object,
        _contentService.Object,
        Mock.Of<ILanguageService>(),
        _evaluation.Object,
        _tracker.Object,
        Mock.Of<IContentCheckAgentPublishAssessor>(),
        new RunContentChecksEntryMapper(
            _policies.Object,
            new ContentCheckCollection(() => []),
            Mock.Of<IContentTypeService>(),
            Mock.Of<IDataTypeService>(),
            new ContentCheckElementSourceCollection(() => [])));

    private void ContentExists() =>
        _contentService.Setup(s => s.GetById(_contentKey)).Returns(Mock.Of<IContent>(c => c.Key == _contentKey));

    private void Allow(Guid key) => _authorizer
        .Setup(a => a.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
        .ReturnsAsync(UmbracoWriteAuthorizationResult.Allowed(Guid.NewGuid()));

    private void Deny(Guid key) => _authorizer
        .Setup(a => a.AuthorizeContentAsync(ActionUpdate.ActionLetter, key, null))
        .ReturnsAsync(UmbracoWriteAuthorizationResult.Denied("no"));

    [Test]
    public async Task RunChecks_WhenUserMayNotUpdate_ReturnsPlainFailureWithoutEvaluatingOrCountingARound()
    {
        ContentExists();
        Deny(_contentKey);

        var result = (RunContentChecksResult)await RunTool().ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.Multiple(() =>
        {
            Assert.That(result.Success, Is.False);
            Assert.That(result.Round, Is.Zero);
            Assert.That(result.MaxRounds, Is.Zero);
            Assert.That(result.Entries, Is.Empty);
            Assert.That(result.Message, Is.Not.Null);
        });
        _contentService.Verify(s => s.GetById(It.IsAny<Guid>()), Times.Never);
        _tracker.Verify(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
        _evaluation.VerifyNoOtherCalls();
    }

    [Test]
    public async Task RunChecks_DeniedAndNonexistent_GiveTheSameResult()
    {
        Deny(_contentKey);
        var denied = (RunContentChecksResult)await RunTool().ExecuteAsync(new RunContentChecksArgs(_contentKey));

        var missingKey = Guid.NewGuid();
        Allow(missingKey);
        var missing = (RunContentChecksResult)await RunTool().ExecuteAsync(new RunContentChecksArgs(missingKey));

        Assert.That(missing, Is.EqualTo(denied with { ContentKey = missingKey }));
    }

    [Test]
    public async Task RunChecks_WhenUserMayUpdate_CountsARoundAndEvaluates()
    {
        ContentExists();
        Allow(_contentKey);
        _tracker.Setup(t => t.RecordRound(_contentKey, null, null)).Returns(new ContentCheckAgentRoundStatus { Round = 6, MaxRounds = 5 });

        // The cap is hit at once, so the test stops after the round is counted: the gate let it through.
        var result = (RunContentChecksResult)await RunTool().ExecuteAsync(new RunContentChecksArgs(_contentKey));

        _tracker.Verify(t => t.RecordRound(_contentKey, null, null), Times.Once);
        Assert.That(result.RoundCapReached, Is.True);
    }

    /// <summary>The tool on the real AI write authorizer, over a stubbed CMS permission check.</summary>
    private IAITool ToolWithRealAuthorizer(IUser? user, Func<string, bool> deniedFor)
    {
        var permissions = new Mock<IContentPermissionAuthorizer>();
        permissions
            .Setup(p => p.IsDeniedAsync(It.IsAny<IUser>(), _contentKey, It.IsAny<string>()))
            .ReturnsAsync((IUser _, Guid _, string letter) => deniedFor(letter));
        var security = new Mock<IBackOfficeSecurity>();
        security.SetupGet(s => s.CurrentUser).Returns(user);
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        accessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);

        ContentExists();
        return new RunContentChecksTool(
            new UmbracoWriteAuthorizer(permissions.Object, Mock.Of<IMediaPermissionAuthorizer>(), accessor.Object),
            _contentService.Object,
            Mock.Of<ILanguageService>(),
            _evaluation.Object,
            _tracker.Object,
            Mock.Of<IContentCheckAgentPublishAssessor>(),
            new RunContentChecksEntryMapper(
                _policies.Object,
                new ContentCheckCollection(() => []),
                Mock.Of<IContentTypeService>(),
                Mock.Of<IDataTypeService>(),
                new ContentCheckElementSourceCollection(() => [])));
    }

    private static IUser ContentUser() =>
        Mock.Of<IUser>(u => u.Key == Guid.NewGuid() && u.AllowedSections == new[] { Cms.Core.Constants.Applications.Content });

    [Test]
    public async Task RunChecks_WithUpdatePermission_CountsARound()
    {
        _tracker.Setup(t => t.RecordRound(_contentKey, null, null)).Returns(new ContentCheckAgentRoundStatus { Round = 6, MaxRounds = 5 });

        await ToolWithRealAuthorizer(ContentUser(), letter => letter != ActionUpdate.ActionLetter)
            .ExecuteAsync(new RunContentChecksArgs(_contentKey));

        _tracker.Verify(t => t.RecordRound(_contentKey, null, null), Times.Once);
    }

    [Test]
    public async Task RunChecks_WithBrowseOnly_RefusesAndCountsNoRound()
    {
        // Browse is allowed, anything else (Update) denied.
        var tool = ToolWithRealAuthorizer(ContentUser(), letter => letter != ActionBrowse.ActionLetter);

        var result = (RunContentChecksResult)await tool.ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.That(result.Success, Is.False);
        _tracker.Verify(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public async Task RunChecks_OutsideStartNodes_RefusesAndCountsNoRound()
    {
        // The CMS check reports a page outside the user's start nodes as denied for every permission.
        var tool = ToolWithRealAuthorizer(ContentUser(), _ => true);

        var result = (RunContentChecksResult)await tool.ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.That(result.Success, Is.False);
        _tracker.Verify(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
    }

    [Test]
    public async Task RunChecks_WithNoUser_RefusesAndCountsNoRound()
    {
        var tool = ToolWithRealAuthorizer(null, _ => false);

        var result = (RunContentChecksResult)await tool.ExecuteAsync(new RunContentChecksArgs(_contentKey));

        Assert.That(result.Success, Is.False);
        _tracker.Verify(t => t.RecordRound(It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>()), Times.Never);
    }

    private IAITool ListTool(IEnumerable<string>? sections)
    {
        var accessor = new Mock<IBackOfficeSecurityAccessor>();
        if (sections is not null)
        {
            var user = new Mock<IUser>();
            user.SetupGet(u => u.AllowedSections).Returns(sections);
            var security = new Mock<IBackOfficeSecurity>();
            security.SetupGet(s => s.CurrentUser).Returns(user.Object);
            accessor.SetupGet(a => a.BackOfficeSecurity).Returns(security.Object);
        }

        return new ListContentCheckPoliciesTool(_policies.Object, accessor.Object, new ContentCheckCollection(() => []), Mock.Of<IContentTypeService>());
    }

    [Test]
    public async Task ListPolicies_WithContentChecksSection_ReturnsPolicies()
    {
        var result = await ListTool([ContentChecksConstants.Sections.ContentChecks]).ExecuteAsync(null);

        Assert.That(result, Is.InstanceOf<IReadOnlyList<ContentCheckPolicySummary>>());
        _policies.Verify(p => p.GetAllPoliciesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [TestCase(null)]
    [TestCase("content")]
    public async Task ListPolicies_WithoutSectionOrUser_RefusesWithoutReadingPolicies(string? section)
    {
        var result = await ListTool(section is null ? null : [section]).ExecuteAsync(null);

        Assert.That(result, Is.InstanceOf<ContentCheckToolRefusal>().With.Property("Success").False);
        _policies.Verify(p => p.GetAllPoliciesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }
}
