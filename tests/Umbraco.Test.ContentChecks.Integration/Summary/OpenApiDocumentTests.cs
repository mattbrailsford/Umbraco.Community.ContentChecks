using System.Linq.Expressions;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Api.Management.Controllers.Security;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.ManagementApi;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckResults.Controllers;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Summary;

/// <summary>
/// The package's OpenAPI document, built over HTTP on Umbraco's in-memory test server. Building it
/// runs every action through the CMS's security transformer, so one action declaring a response
/// the transformer also adds (a 403 on an authorized action) turns the whole document into a 500.
/// </summary>
public class OpenApiDocumentTests
{
    [TestFixture]
    [UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest, Boot = true)]
    public class GivenTheContentChecksManagementApiDocumentIsRequested : ManagementApiTest<BackOfficeController>
    {
        private HttpResponseMessage _response = null!;
        private string _body = null!;

        protected override Expression<Func<BackOfficeController, object>> MethodSelector { get; set; } =
            x => x.Authorize(CancellationToken.None);

        protected override void CustomMvcSetup(IMvcBuilder mvcBuilder)
            => mvcBuilder.AddApplicationPart(typeof(ByContentKeyCheckResultsController).Assembly);

        public override void Setup()
        {
            InMemoryConfiguration["Tests:Database:DatabaseType"] = "Sqlite";
            InMemoryConfiguration["Tests:Database:PrepareThreadCount"] = "1";
            InMemoryConfiguration["Tests:Database:SchemaDatabaseCount"] = "1";
            InMemoryConfiguration["Tests:Database:EmptyDatabasesCount"] = "1";
            base.Setup();
        }

        [SetUp]
        public async Task SetUp()
        {
            _response = await Client.GetAsync("/umbraco/openapi/content-checks-management.json");
            _body = await _response.Content.ReadAsStringAsync();
        }

        [Test]
        public void TheResponseIs200() => Assert.That(_response.StatusCode, Is.EqualTo(HttpStatusCode.OK), _body);

        [Test]
        public void TheCheckSummaryRouteIsListed()
            => Assert.That(_body, Does.Contain("/umbraco/content-checks/management/api/v1/check-summary/{contentKey}"));

        [Test]
        public void StartingARunDocumentsTheNotFoundAndForbiddenAnswers()
        {
            var responses = System.Text.Json.JsonDocument.Parse(_body).RootElement
                .GetProperty("paths")
                .GetProperty("/umbraco/content-checks/management/api/v1/evaluation")
                .GetProperty("post")
                .GetProperty("responses");

            Assert.Multiple(() =>
            {
                Assert.That(responses.TryGetProperty("404", out _), Is.True, "404");
                Assert.That(responses.TryGetProperty("403", out _), Is.True, "403");
            });
        }
    }
}
