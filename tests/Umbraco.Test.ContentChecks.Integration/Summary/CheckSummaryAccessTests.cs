// SUM-5 — Editors can see and run checks on pages they can browse
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.TestServerTest;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckResults.Controllers;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Summary;

/// <summary>
/// The real entry point for the check summary: the Management API controllers and the run hub,
/// called over HTTP on Umbraco's in-memory test server, as a Browse-only editor and as a
/// section-only user.
/// </summary>
/// <remarks>
/// Users are arranged in T9: a user group with Browse on the document and no Content Checks
/// section, and one with the section but no Browse, then <c>Client</c> authenticated as a user in
/// that group (see <c>ManagementApiTest&lt;T&gt;.AuthenticateWithSectionsAsync</c> for the shape).
/// </remarks>
public class CheckSummaryAccessTests
{
    [UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
    public abstract class CheckSummaryTestServer : UmbracoTestServerTestBase
    {
        protected const string ManagementApiRoot = "/umbraco/content-checks/management/api/v1";

        protected IContent Document { get; private set; } = null!;

        protected static string SummaryUrl(Guid contentKey) => $"{ManagementApiRoot}/check-summary/{contentKey}";

        protected static string ResultsUrl(Guid contentKey) => $"{ManagementApiRoot}/check-results/{contentKey}";

        protected static string StartRunUrl => $"{ManagementApiRoot}/evaluation";

        // The test server only serves controllers from the CMS assemblies unless told otherwise,
        // so without this every package endpoint answers 404 -- see umbraco-dotnet-testing.
        protected override void CustomMvcSetup(IMvcBuilder mvcBuilder)
            => mvcBuilder.AddApplicationPart(typeof(ByContentKeyCheckResultsController).Assembly);

        // Same SQLite test database settings as the package's other integration tests. The test
        // server reads them from InMemoryConfiguration, not SetUpTestConfiguration.
        public override void Setup()
        {
            InMemoryConfiguration["Tests:Database:DatabaseType"] = "Sqlite";
            InMemoryConfiguration["Tests:Database:PrepareThreadCount"] = "1";
            InMemoryConfiguration["Tests:Database:SchemaDatabaseCount"] = "1";
            InMemoryConfiguration["Tests:Database:EmptyDatabasesCount"] = "1";
            base.Setup();
        }

        /// <summary>
        /// A saved "Home" page with a Mandatory "required title" check on its type.
        /// </summary>
        protected async Task CreateCheckedDocumentTypeAndDocumentAsync()
        {
            var contentTypeService = GetRequiredService<IContentTypeService>();
            var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
            await contentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);

            await GetRequiredService<IContentCheckPolicyService>().SavePolicyAsync(new ContentCheckPolicy
            {
                Alias = "required-title",
                Name = "Required title",
                ContentTypeKey = pageType.Key,
                Checks =
                [
                    new ContentCheckPolicyCheck
                    {
                        CheckTypeAlias = "required-property",
                        Config = new ContentCheckConfig
                        {
                            Config = JsonSerializer.SerializeToElement(new { propertyAlias = "title" }),
                        },
                        RequirementLevel = RequirementLevel.Mandatory,
                    },
                ],
            });

            var content = ContentBuilder.CreateSimpleContent(pageType, "Home");
            GetRequiredService<IContentService>().Save(content);
            Document = content;
        }
    }

    // ---------------------------------------------------------------- Happy path
    [TestFixture]
    public class GivenABrowseOnlyUserRequestingTheSummary : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T9: authenticate Client as a user with Browse on Document and no Content Checks section.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs200()
        {
            // var response = await Client.GetAsync(SummaryUrl(Document.Key));
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.Fail("Pending: GET check-summary/{key} as a Browse-only user returns 200");
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserStartingARunForThatOneDocument : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T10: authenticate Client as a user with Browse on Document and no Content Checks section.
        }

        [Test]
        [Ignore("Pending")]
        public void TheRunStarts()
        {
            // var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.Fail("Pending: POST evaluation for the one document as a Browse-only user returns 201");
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserWhoStartedARunOnTheDocument : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T10: authenticate Client as a Browse-only user and start a run for Document; keep its run id.
        }

        [Test]
        [Ignore("Pending")]
        public void JoiningTheRunOnTheRunHubDeliversItsProgress()
        {
            // Connect a HubConnection to Constants.ManagementApi.RunHubPath on the test server as that
            // user, call JoinRun(runId), and collect "progress" messages.
            // Assert.That(progressMessages, Is.Not.Empty);
            Assert.Fail("Pending: a Browse-only user joining their run on the run hub receives its progress");
        }
    }

    // ---------------------------------------------------------------- Sad path / edge cases
    [TestFixture]
    public class GivenASectionOnlyUserWithoutBrowseRequestingTheSummary : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T9: authenticate Client as a user with the Content Checks section and no Browse on Document.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs403()
        {
            // var response = await Client.GetAsync(SummaryUrl(Document.Key));
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.Fail("Pending: GET check-summary/{key} without Browse returns 403");
        }
    }

    [TestFixture]
    public class GivenAUserWithoutBrowseStartingARunForTheDocument : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T10: authenticate Client as a user with no Browse on Document.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs403()
        {
            // var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.Fail("Pending: POST evaluation without Browse on the document returns 403");
        }
    }

    [TestFixture]
    public class GivenAContentKeyThatMatchesNoDocument : CheckSummaryTestServer
    {
        private Guid _unknownKey;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            _unknownKey = Guid.NewGuid();

            // T8: authenticate Client as an admin, so only the missing document can explain a 404.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs404()
        {
            // var response = await Client.GetAsync(SummaryUrl(_unknownKey));
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.Fail("Pending: GET check-summary/{unknown key} returns 404");
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserRequestingTheExistingResultsEndpoint : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // T9: authenticate Client as a user with Browse on Document and no Content Checks section.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs403()
        {
            // var response = await Client.GetAsync(ResultsUrl(Document.Key));
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.Fail("Pending: GET check-results/{key} as a Browse-only user returns 403");
        }
    }
}
