using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.TestServerTest;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Extensions;
using Umbraco.Community.ContentChecks.Web.Api.Management.Policies.Controllers;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Policies;

/// <summary>
/// A policy save through the Management API is refused, and stores nothing, when a check's config
/// breaks the rules its fields declare (here: the required property alias of "required-property").
/// </summary>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest, Boot = true)]
public class PolicyConfigValidationApiIntegrationTests : UmbracoTestServerTestBase
{
    private const string PoliciesUrl = "/umbraco/content-checks/management/api/v1/policies";

    private IContentCheckPolicyService PolicyService => GetRequiredService<IContentCheckPolicyService>();

    protected override void CustomMvcSetup(IMvcBuilder mvcBuilder)
        => mvcBuilder.AddApplicationPart(typeof(CreatePolicyController).Assembly);

    // The test host has no real backoffice login; this test is about validation, not access, so
    // every authorization policy is replaced by one that always succeeds.
    protected override void CustomTestAuthSetup(IServiceCollection services)
    {
        base.CustomTestAuthSetup(services);
        services.AddSingleton<IAuthorizationPolicyProvider, AllowAllPolicyProvider>();
    }

    protected override void CustomTestSetup(IUmbracoBuilder builder) => builder.AddContentChecks();

    [Test]
    public async Task Create_CheckConfigBreaksRule_Returns400NamingCheckAndFieldAndStoresNothing()
    {
        var key = Guid.NewGuid();

        var response = await Client.PostAsJsonAsync(PoliciesUrl, Request(key, "alpha", """{ "propertyAlias": "" }"""));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.That(problem!.Detail, Does.Contain("Required property").And.Contain("Property alias"));
        Assert.That(await PolicyService.GetPolicyAsync(key), Is.Null);
    }

    [Test]
    public async Task Create_ValidConfig_Returns201()
    {
        var response = await Client.PostAsJsonAsync(PoliciesUrl, Request(Guid.NewGuid(), "beta", """{ "propertyAlias": "title" }"""));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
    }

    [Test]
    public async Task Update_CheckConfigBreaksRule_Returns400AndKeepsStoredPolicy()
    {
        var key = Guid.NewGuid();
        var created = await Client.PostAsJsonAsync(PoliciesUrl, Request(key, "gamma", """{ "propertyAlias": "title" }"""));
        Assert.That(created.StatusCode, Is.EqualTo(HttpStatusCode.Created), await created.Content.ReadAsStringAsync());

        var response = await Client.PutAsJsonAsync($"{PoliciesUrl}/{key}", Request(key, "gamma", """{ "propertyAlias": "" }"""));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        var stored = await PolicyService.GetPolicyAsync(key);
        Assert.That(stored!.Checks.Single().Config.Config!.Value.GetProperty("propertyAlias").GetString(), Is.EqualTo("title"));
    }

    [Test]
    public async Task Create_CriterionNumberOutsideItsRange_Returns400NamingCriterionAndStoresNothing()
    {
        var key = Guid.NewGuid();

        var response = await Client.PostAsJsonAsync(
            PoliciesUrl,
            Request(key, "delta", """{ "criteria": { "alt-length": { "enabled": true, "min": 10, "max": 5000 } } }""", "images"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.That(problem!.Detail, Does.Contain("Maximum length").And.Contain("between 1 and 1000"));
        Assert.That(await PolicyService.GetPolicyAsync(key), Is.Null);
    }

    private static object Request(Guid key, string alias, string configJson, string checkTypeAlias = "required-property") => new
    {
        key,
        alias,
        name = alias,
        contentTypeKey = Guid.NewGuid(),
        checks = new[]
        {
            new
            {
                key = Guid.NewGuid(),
                checkTypeAlias,
                config = JsonDocument.Parse(configJson).RootElement.Clone(),
            },
        },
    };

    private sealed class AllowAllPolicyProvider : IAuthorizationPolicyProvider
    {
        private static readonly AuthorizationPolicy _allowAll = new AuthorizationPolicyBuilder().RequireAssertion(_ => true).Build();

        public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => Task.FromResult(_allowAll);

        public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => Task.FromResult<AuthorizationPolicy?>(null);

        public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName) => Task.FromResult<AuthorizationPolicy?>(_allowAll);
    }
}
