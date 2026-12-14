// SUM-5 — Editors can see and run checks on pages they can browse
using System.Linq.Expressions;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Api.Management.Controllers.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Builders.Extensions;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.ManagementApi;
using Umbraco.Community.ContentChecks.Core;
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
    [UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest, Boot = true)]
    public abstract class CheckSummaryTestServer : ManagementApiTest<BackOfficeController>
    {
        // ManagementApiTest<T> only uses T to build a URL it isn't asked for here; the package's
        // own controllers aren't ManagementApiControllerBase, so a CMS one stands in.
        protected override Expression<Func<BackOfficeController, object>> MethodSelector { get; set; } =
            x => x.Authorize(CancellationToken.None);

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
        /// Signs <c>Client</c> in as a user in a new group with the given sections, and Browse on
        /// <see cref="Document"/> only when <paramref name="withBrowse"/> is set.
        /// </summary>
        protected async Task AuthenticateAsync(string[] sections, bool withBrowse)
        {
            var group = new UserGroupBuilder()
                .WithAlias(withBrowse ? "browseGroup" : "noBrowseGroup")
                .WithName("Test group")
                .WithAllowedSections(sections)
                .WithPermissions(withBrowse ? new HashSet<string> { ActionBrowse.ActionLetter } : new HashSet<string>())
                .Build();
            var created = await GetRequiredService<IUserGroupService>().CreateAsync(group, Constants.Security.SuperUserKey);
            Assert.That(created.Success, Is.True, created.Status.ToString());

            await AuthenticateClientAsync(Client, "user@example.com", "1234567890", created.Result.Key);
        }

        /// <summary>A user with Browse on the document and only the Content section, not Content Checks.</summary>
        protected Task AuthenticateBrowseOnlyAsync() => AuthenticateAsync([Constants.Applications.Content], withBrowse: true);

        /// <summary>A user with the Content Checks section but no Browse permission at all.</summary>
        protected Task AuthenticateSectionOnlyAsync() => AuthenticateAsync([ContentChecksConstants.Sections.ContentChecks], withBrowse: false);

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

            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task TheResponseIs200()
        {
            var response = await Client.GetAsync(SummaryUrl(Document.Key));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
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

            await AuthenticateSectionOnlyAsync();
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.GetAsync(SummaryUrl(Document.Key));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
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
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task TheResponseIs404()
        {
            var response = await Client.GetAsync(SummaryUrl(_unknownKey));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));

            // The route's own answer, not a missing route's empty 404.
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Content not found"));
        }
    }

    [TestFixture]
    public class GivenACheckedDocumentThatWasNeverRun : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task TheResponseIs200WithTheSummaryShape()
        {
            var response = await Client.GetAsync(SummaryUrl(Document.Key));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());

            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var root = body.RootElement;
            Assert.Multiple(() =>
            {
                Assert.That(root.GetProperty("state").GetString(), Is.EqualTo("NeverChecked"));
                Assert.That(root.GetProperty("mustFix").GetArrayLength(), Is.EqualTo(0));
                Assert.That(root.GetProperty("suggestions").GetArrayLength(), Is.EqualTo(0));
                Assert.That(root.GetProperty("blocksPublish").GetBoolean(), Is.False);
                Assert.That(root.TryGetProperty("passedCount", out _), Is.True);
                Assert.That(root.TryGetProperty("notEvaluatedCount", out _), Is.True);
                Assert.That(root.TryGetProperty("totalCount", out _), Is.True);
            });
        }
    }

    [TestFixture]
    public class GivenADocumentWithAStoredFailure : CheckSummaryTestServer
    {
        private JsonElement _root;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            // Empty the required title, then store what a run of the checks produced for it.
            var contentService = GetRequiredService<IContentService>();
            Document.SetValue("title", string.Empty);
            contentService.Save(Document);

            var report = await GetRequiredService<IContentCheckEvaluationService>().EvaluateAsync(Document);
            var ranAtUtc = DateTime.UtcNow;
            var stored = report.Entries.Select(entry => new ContentCheckStoredResult
            {
                ContentKey = Document.Key,
                ContentStamp = report.ContentStamp,
                Path = entry.Path,
                CheckTypeAlias = entry.Entry.CheckTypeAlias,
                CheckKey = entry.Entry.CheckKey,
                Result = entry.Entry.Result,
                RanAtUtc = ranAtUtc,
            }).ToList();
            await GetRequiredService<IContentCheckResultService>()
                .ReplaceForContentAsync(Document.Key, culture: null, segment: null, stored);

            await AuthenticateBrowseOnlyAsync();

            var response = await Client.GetAsync(SummaryUrl(Document.Key));
            var json = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), json);
            _root = JsonDocument.Parse(json).RootElement.Clone();
        }

        [Test]
        public void TheStateIsCheckedWithOneMustFixRow()
        {
            Assert.Multiple(() =>
            {
                Assert.That(_root.GetProperty("state").GetString(), Is.EqualTo("Checked"));
                Assert.That(_root.GetProperty("mustFix").GetArrayLength(), Is.EqualTo(1));
                Assert.That(_root.GetProperty("checkedAtUtc").GetString(), Does.EndWith("Z"));
            });
        }

        [Test]
        public void TheRowCarriesTheSpecKeys()
        {
            var row = _root.GetProperty("mustFix")[0];
            var place = row.GetProperty("places")[0];
            Assert.Multiple(() =>
            {
                Assert.That(row.GetProperty("key").GetString(), Is.EqualTo(row.GetProperty("checkKey").GetGuid().ToString()));
                Assert.That(row.GetProperty("checkTypeAlias").GetString(), Is.EqualTo("required-property"));
                Assert.That(row.GetProperty("instruction").GetString(), Is.Not.Empty);
                Assert.That(row.TryGetProperty("guidance", out _), Is.True);
                Assert.That(row.GetProperty("where").GetArrayLength(), Is.GreaterThan(0));
                Assert.That(row.GetProperty("isWholePage").GetBoolean(), Is.False);
                Assert.That(place.GetProperty("propertyAlias").GetString(), Is.EqualTo("title"));
                Assert.That(place.GetProperty("path").GetArrayLength(), Is.EqualTo(0));
                Assert.That(place.TryGetProperty("advice", out _), Is.True);
            });
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserRequestingTheExistingResultsEndpoint : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.GetAsync(ResultsUrl(Document.Key));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }
}
