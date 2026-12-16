// SUM-5 — Editors can see checks on pages they can browse, and run them on pages they can update
using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Json;
using System.Text;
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
using Umbraco.Community.ContentChecks.Web.Runs;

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
        /// Signs <c>Client</c> in as a user in a new group with the given sections, and Browse and/or
        /// Update on <see cref="Document"/> as asked. <paramref name="startNodeId"/> limits the group
        /// to a start node.
        /// </summary>
        protected async Task AuthenticateAsync(string[] sections, bool withBrowse, bool withUpdate = false, int? startNodeId = null)
        {
            var permissions = new HashSet<string>();
            if (withBrowse)
            {
                permissions.Add(ActionBrowse.ActionLetter);
            }

            if (withUpdate)
            {
                permissions.Add(ActionUpdate.ActionLetter);
            }

            var builder = new UserGroupBuilder()
                .WithAlias($"group{string.Concat(permissions)}")
                .WithName("Test group")
                .WithAllowedSections(sections)
                .WithPermissions(permissions);
            if (startNodeId is { } startNode)
            {
                builder = builder.WithStartContentId(startNode);
            }

            var created = await GetRequiredService<IUserGroupService>().CreateAsync(builder.Build(), Constants.Security.SuperUserKey);
            Assert.That(created.Success, Is.True, created.Status.ToString());

            await AuthenticateClientAsync(Client, "user@example.com", "1234567890", created.Result.Key);
        }

        /// <summary>A user with Browse on the document and only the Content section, not Content Checks.</summary>
        protected Task AuthenticateBrowseOnlyAsync() => AuthenticateAsync([Constants.Applications.Content], withBrowse: true);

        /// <summary>A user with Update (and Browse) on the document and only the Content section.</summary>
        protected Task AuthenticateUpdaterAsync(int? startNodeId = null)
            => AuthenticateAsync([Constants.Applications.Content], withBrowse: true, withUpdate: true, startNodeId);

        /// <summary>A user with the Content Checks section but no Browse or Update permission at all.</summary>
        protected Task AuthenticateSectionOnlyAsync() => AuthenticateAsync([ContentChecksConstants.Sections.ContentChecks], withBrowse: false);

        /// <summary>A user with the Content Checks section and Update (and Browse) on the document.</summary>
        protected Task AuthenticateSectionUpdaterAsync()
            => AuthenticateAsync([Constants.Applications.Content, ContentChecksConstants.Sections.ContentChecks], withBrowse: true, withUpdate: true);

        /// <summary>A user with the Content section and no Browse permission, and no Content Checks section.</summary>
        protected Task AuthenticateNoBrowseAsync() => AuthenticateAsync([Constants.Applications.Content], withBrowse: false);

        protected static string RunHubUrl => Web.Constants.ManagementApi.RunHubPath;

        /// <summary>
        /// Starts a run for the given keys through the run tracker, bypassing the endpoint.
        /// </summary>
        protected Guid StartRunDirectly(params Guid[] contentKeys)
            => GetRequiredService<IContentCheckRunTracker>().StartRun(contentKeys).RunId;

        /// <summary>
        /// Joins a run on the run hub as <c>Client</c>'s user over SignalR's long-polling transport,
        /// written out as raw HTTP because the test project has no SignalR client. Returns the names
        /// of the messages the hub pushed and the error its JoinRun answer carried, if any.
        /// </summary>
        protected async Task<(List<string> Messages, string? Error)> JoinRunAsync(Guid runId)
        {
            const char separator = '\u001e';
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));

            var negotiate = await Client.PostAsync($"{RunHubUrl}/negotiate?negotiateVersion=1", null, cts.Token);
            Assert.That(negotiate.StatusCode, Is.EqualTo(HttpStatusCode.OK), "negotiate");
            using var negotiated = JsonDocument.Parse(await negotiate.Content.ReadAsStringAsync(cts.Token));
            var transportUrl = $"{RunHubUrl}?id={Uri.EscapeDataString(negotiated.RootElement.GetProperty("connectionToken").GetString()!)}";

            async Task SendAsync(string json)
                => (await Client.PostAsync(transportUrl, new StringContent(json + separator, Encoding.UTF8), cts.Token)).EnsureSuccessStatusCode();

            await SendAsync("{\"protocol\":\"json\",\"version\":1}");
            await SendAsync($"{{\"type\":1,\"invocationId\":\"1\",\"target\":\"JoinRun\",\"arguments\":[\"{runId}\"]}}");

            var messages = new List<string>();
            string? error = null;
            while (!cts.IsCancellationRequested)
            {
                var poll = await Client.GetAsync(transportUrl, cts.Token);
                if (poll.StatusCode != HttpStatusCode.OK)
                {
                    continue;
                }

                foreach (var frame in (await poll.Content.ReadAsStringAsync(cts.Token)).Split(separator, StringSplitOptions.RemoveEmptyEntries))
                {
                    using var message = JsonDocument.Parse(frame);
                    var type = message.RootElement.TryGetProperty("type", out var t) ? t.GetInt32() : 0;
                    if (type == 1)
                    {
                        messages.Add(message.RootElement.GetProperty("target").GetString()!);
                    }
                    else if (type == 3)
                    {
                        error = message.RootElement.TryGetProperty("error", out var e) ? e.GetString() : null;
                        return (messages, error);
                    }
                }
            }

            throw new TimeoutException("The hub never answered JoinRun.");
        }

        /// <summary>
        /// A saved "Home" page with a Mandatory "required title" check on its type.
        /// </summary>
        protected async Task CreateCheckedDocumentTypeAndDocumentAsync(bool variesByCulture = false)
        {
            var contentTypeService = GetRequiredService<IContentTypeService>();
            var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
            if (variesByCulture)
            {
                pageType.Variations = ContentVariation.Culture;
                foreach (var propertyType in pageType.PropertyTypes)
                {
                    propertyType.Variations = ContentVariation.Culture;
                }
            }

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

            var content = variesByCulture
                ? ContentBuilder.CreateSimpleContent(pageType, "Home", culture: "en-US")
                : ContentBuilder.CreateSimpleContent(pageType, "Home");
            if (variesByCulture)
            {
                content.SetCultureName("Home", "en-US");
            }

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
    public class GivenAnUpdaterStartingARunForThatOneDocument : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheRunStarts()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created), await response.Content.ReadAsStringAsync());
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserStartingARunForThatOneDocument : CheckSummaryTestServer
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
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenAnUpdaterOutsideTheirStartNodesStartingARun : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            var other = ContentBuilder.CreateSimpleContent(GetRequiredService<IContentTypeService>().Get(Document.ContentType.Key)!, "Other");
            GetRequiredService<IContentService>().Save(other);

            await AuthenticateUpdaterAsync(startNodeId: other.Id);
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenAnUpdaterStartingARunForAnUnknownPage : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs404AndNoRunStarts()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Guid.NewGuid() } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), await response.Content.ReadAsStringAsync());
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Contain("Content not found"));
        }
    }

    [TestFixture]
    public class GivenASectionUserWithoutUpdateStartingARun : CheckSummaryTestServer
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
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key, Guid.NewGuid() } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenTheSummaryRequestedByAnUpdater : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task CanRunIsTrue()
        {
            using var body = JsonDocument.Parse(await Client.GetStringAsync(SummaryUrl(Document.Key)));
            Assert.That(body.RootElement.GetProperty("canRun").GetBoolean(), Is.True);
        }
    }

    [TestFixture]
    public class GivenTheSummaryRequestedByABrowseOnlyUser : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task CanRunIsFalse()
        {
            using var body = JsonDocument.Parse(await Client.GetStringAsync(SummaryUrl(Document.Key)));
            Assert.That(body.RootElement.GetProperty("canRun").GetBoolean(), Is.False);
        }
    }

    [TestFixture]
    public class GivenAnUpdaterWithoutSectionAccessStartingARunOverTwoPages : CheckSummaryTestServer
    {
        private Guid _otherKey;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            var other = ContentBuilder.CreateSimpleContent(GetRequiredService<IContentTypeService>().Get(Document.ContentType.Key)!, "Other");
            GetRequiredService<IContentService>().Save(other);
            _otherKey = other.Key;

            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key, _otherKey } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenNoUserStartingARun : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp() => await CreateCheckedDocumentTypeAndDocumentAsync();

        [Test]
        public async Task TheResponseIs401()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserWatchingARunOnTheDocument : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();

            _runId = StartRunDirectly(Document.Key);
            await AuthenticateBrowseOnlyAsync();
        }

        private Guid _runId;

        [Test]
        public async Task JoiningTheRunOnTheRunHubDeliversItsProgress()
        {
            var (messages, error) = await JoinRunAsync(_runId);
            Assert.Multiple(() =>
            {
                Assert.That(error, Is.Null);
                Assert.That(messages, Does.Contain("progress"));
            });
        }
    }

    [TestFixture]
    public class GivenABrowseOnlyUserJoiningARunOnMoreThanOneDocument : CheckSummaryTestServer
    {
        private Guid _runId;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            var other = ContentBuilder.CreateSimpleContent(GetRequiredService<IContentTypeService>().Get(Document.ContentType.Key)!, "Other");
            GetRequiredService<IContentService>().Save(other);

            _runId = StartRunDirectly(Document.Key, other.Key);
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task TheHubRefusesAndPushesNoProgress()
        {
            var (messages, error) = await JoinRunAsync(_runId);
            Assert.Multiple(() =>
            {
                Assert.That(error, Does.Contain("Forbidden"));
                Assert.That(messages, Is.Empty);
            });
        }

        [Test]
        public async Task StartingThatRunIsRefused()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key, Guid.NewGuid() } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenAUserWithoutBrowseJoiningARunOnTheDocument : CheckSummaryTestServer
    {
        private Guid _runId;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            _runId = StartRunDirectly(Document.Key);
            await AuthenticateNoBrowseAsync();
        }

        [Test]
        public async Task TheHubRefusesAndPushesNoProgress()
        {
            var (messages, error) = await JoinRunAsync(_runId);
            Assert.Multiple(() =>
            {
                Assert.That(error, Does.Contain("Forbidden"));
                Assert.That(messages, Is.Empty);
            });
        }
    }

    [TestFixture]
    public class GivenASectionUserWithUpdateStartingAndJoiningARun : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateSectionUpdaterAsync();
        }

        [Test]
        public async Task ABatchRunStartsAndCanBeJoined()
        {
            var other = ContentBuilder.CreateSimpleContent(GetRequiredService<IContentTypeService>().Get(Document.ContentType.Key)!, "Other");
            GetRequiredService<IContentService>().Save(other);

            var start = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key, other.Key } });
            Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Created), await start.Content.ReadAsStringAsync());
            using var body = JsonDocument.Parse(await start.Content.ReadAsStringAsync());

            var (messages, error) = await JoinRunAsync(body.RootElement.GetProperty("runId").GetGuid());
            Assert.Multiple(() =>
            {
                Assert.That(error, Is.Null);
                Assert.That(messages, Does.Contain("progress"));
            });
        }
    }

    // ---------------------------------------------------------------- Culture-variant pages
    [TestFixture]
    public class GivenACultureVariantDocumentAfterARun : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync(variesByCulture: true);

            // The run's own evaluator stores a variant page's results under each culture.
            var evaluator = ActivatorUtilities.CreateInstance<ContentCheckItemEvaluator>(Services);
            await evaluator.EvaluateAndStoreAsync(Document, progress: null, CancellationToken.None);

            await AuthenticateBrowseOnlyAsync();
        }

        private async Task<string> StateAsync(string url)
        {
            using var body = JsonDocument.Parse(await Client.GetStringAsync(url));
            return body.RootElement.GetProperty("state").GetString()!;
        }

        [Test]
        public async Task TheSummaryForItsCultureIsChecked()
            => Assert.That(await StateAsync($"{SummaryUrl(Document.Key)}?culture=en-US"), Is.EqualTo("Checked"));

        [Test]
        public async Task TheSummaryWithNoCultureIsNeverChecked()
            => Assert.That(await StateAsync(SummaryUrl(Document.Key)), Is.EqualTo("NeverChecked"));
    }

    // ---------------------------------------------------------------- Polling a run
    [TestFixture]
    public class GivenAnUpdaterWithoutSectionAccessPollingTheirOwnSinglePageRun : CheckSummaryTestServer
    {
        private Guid _runId;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            var start = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(start.StatusCode, Is.EqualTo(HttpStatusCode.Created), await start.Content.ReadAsStringAsync());
            using var body = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
            _runId = body.RootElement.GetProperty("runId").GetGuid();
        }

        [Test]
        public async Task TheResponseIs200()
        {
            var response = await Client.GetAsync($"{StartRunUrl}/{_runId}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        }
    }

    [TestFixture]
    public class GivenAUserWithoutBrowseOrUpdatePollingARunOnTheDocument : CheckSummaryTestServer
    {
        private Guid _runId;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            _runId = StartRunDirectly(Document.Key);
            await AuthenticateNoBrowseAsync();
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.GetAsync($"{StartRunUrl}/{_runId}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    [TestFixture]
    public class GivenAnUpdateOnlyUserWatchingARunOnTheDocument : CheckSummaryTestServer
    {
        private Guid _runId;

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            _runId = StartRunDirectly(Document.Key);
            await AuthenticateAsync([Constants.Applications.Content], withBrowse: false, withUpdate: true);
        }

        [Test]
        public async Task JoiningTheRunOnTheRunHubDeliversItsProgress()
        {
            var (messages, error) = await JoinRunAsync(_runId);
            Assert.Multiple(() =>
            {
                Assert.That(error, Is.Null);
                Assert.That(messages, Does.Contain("progress"));
            });
        }

        [Test]
        public async Task PollingTheRunIsAllowed()
        {
            var response = await Client.GetAsync($"{StartRunUrl}/{_runId}");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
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

            await AuthenticateNoBrowseAsync();
        }

        [Test]
        public async Task TheResponseIs403()
        {
            var response = await Client.PostAsJsonAsync(StartRunUrl, new { contentKeys = new[] { Document.Key } });
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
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
    public class GivenAContentKeyThatMatchesNoDocumentRequestedByAUserWithoutBrowse : CheckSummaryTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateNoBrowseAsync();
        }

        [Test]
        public async Task TheResponseIs404()
        {
            var response = await Client.GetAsync(SummaryUrl(Guid.NewGuid()));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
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
