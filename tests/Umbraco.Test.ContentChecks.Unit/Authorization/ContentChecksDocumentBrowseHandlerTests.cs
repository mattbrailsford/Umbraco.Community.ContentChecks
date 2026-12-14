// SUM-5 -- the summary endpoint is open to anyone with Browse on the document
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Community.ContentChecks.Web.Authorization;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Authorization;

public class ContentChecksDocumentBrowseHandlerTests
{
    private static readonly Guid _key = Guid.NewGuid();

    private Mock<IContentPermissionAuthorizer> _authorizer = null!;
    private Mock<IAuthorizationHelper> _helper = null!;

    [SetUp]
    public void SetUp()
    {
        _authorizer = new Mock<IContentPermissionAuthorizer>();
        _helper = new Mock<IAuthorizationHelper>();
        var user = Mock.Of<IUser>();
        _helper.Setup(h => h.TryGetUmbracoUser(It.IsAny<ClaimsPrincipal>(), out user)).Returns(true);
    }

    private async Task<bool> HandleAsync(object? routeKey, object? resource = null)
    {
        var httpContext = new DefaultHttpContext();
        if (routeKey is not null)
        {
            httpContext.Request.RouteValues["contentKey"] = routeKey;
        }

        var requirement = new ContentChecksDocumentBrowseRequirement();
        var context = new AuthorizationHandlerContext([requirement], new ClaimsPrincipal(), resource ?? httpContext);
        await new ContentChecksDocumentBrowseHandler(_authorizer.Object, _helper.Object).HandleAsync(context);
        return context.HasSucceeded;
    }

    [Test]
    public async Task WhenTheCmsDoesNotDenyBrowseOnTheKey_TheRequirementSucceeds()
    {
        _authorizer.Setup(a => a.IsDeniedAsync(It.IsAny<IUser>(), _key, ActionBrowse.ActionLetter)).ReturnsAsync(false);

        Assert.That(await HandleAsync(_key.ToString()), Is.True);
    }

    [Test]
    public async Task WhenTheCmsDeniesBrowseOnTheKey_TheRequirementDoesNotSucceed()
    {
        _authorizer.Setup(a => a.IsDeniedAsync(It.IsAny<IUser>(), _key, ActionBrowse.ActionLetter)).ReturnsAsync(true);

        Assert.That(await HandleAsync(_key.ToString()), Is.False);
    }

    [Test]
    public async Task WhenTheRouteHasNoKey_TheRequirementDoesNotSucceed()
    {
        Assert.That(await HandleAsync(null), Is.False);
        _authorizer.VerifyNoOtherCalls();
    }

    [Test]
    public async Task WhenTheRouteKeyIsNotAGuid_TheRequirementDoesNotSucceed()
    {
        Assert.That(await HandleAsync("nope"), Is.False);
        _authorizer.VerifyNoOtherCalls();
    }
}
