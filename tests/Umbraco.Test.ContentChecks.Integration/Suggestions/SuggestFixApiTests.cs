// SF5 — Ask for a suggestion over the API
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Tests.Integration.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// <c>POST suggestion</c> on <c>SuggestFixController</c>, called over HTTP on Umbraco's in-memory
/// test server. Reuses the check summary's test server: the same SQLite settings, the Web
/// assembly's controllers, the "Home" page with a Mandatory required-title check, and users with
/// Browse and/or Update on it. Pending until T13 and T14.
/// </summary>
/// <remarks>
/// The controller, its models, the writer seam and the rate limiter don't exist yet, so each spec
/// keeps its act and assert as a comment and fails as pending. T14 registers a scripted fake
/// <c>IContentCheckSuggestionWriter</c> on the test server for the specs that need one.
/// </remarks>
public class SuggestFixApiTests
{
    public abstract class SuggestFixTestServer : CheckSummaryAccessTests.CheckSummaryTestServer
    {
        protected static string SuggestionUrl => $"{ManagementApiRoot}/suggestion";
    }

    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    public class GivenAnUpdaterAndAFieldWithAnOpenProblem : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: Document's title saved empty, so the required-title check fails; the fake writer
            // returns "A real title".
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs200WithStatusSuggested()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, new { contentKey = Document.Key, culture = (string?)null, segment = (string?)null, propertyAlias = "title", path = Array.Empty<object>(), rootValue = "", earlierSuggestions = Array.Empty<string>() });
            // Assert.That((response.StatusCode, StatusOf(response)), Is.EqualTo((HttpStatusCode.OK, "Suggested")));
            Assert.Fail("Pending: POST suggestion by an updater returns 200 with status Suggested");
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC2
    [TestFixture]
    public class GivenAnEditorWithBrowseButNotUpdate : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs403()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.Fail("Pending: POST suggestion without Update on the page returns 403");
        }
    }

    // AC3
    [TestFixture]
    public class GivenAPathToABlockThatIsNotInRootValue : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: a page type with a Block List property; the request's path names an element key that
            // isn't in rootValue.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs404()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestWithUnknownBlockKey);
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
            Assert.Fail("Pending: POST suggestion for a block that isn't in rootValue returns 404");
        }
    }

    // AC4
    [TestFixture]
    public class GivenAFieldWhoseEditorIsAContentPicker : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: a content picker property on the page type, with a failing required check on it.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs400()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForThePicker);
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
            Assert.Fail("Pending: POST suggestion for an unsupported editor returns 400");
        }
    }

    // AC5
    [TestFixture]
    public class GivenNoChatProfileIsFound : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: the fake writer's IsAvailableAsync answers false (or no writer is registered).
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs409()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
            Assert.Fail("Pending: POST suggestion with no writer or chat profile returns 409");
        }
    }

    // AC6
    [TestFixture]
    public class GivenAnEditorWhoMadeTenRequestsInTheLastMinute : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T13/T14: POST suggestion 10 times as this user.
        }

        [Test]
        [Ignore("Pending")]
        public void TheEleventhIs429WithARetryAfterHeader()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That((response.StatusCode, response.Headers.RetryAfter is not null), Is.EqualTo(((HttpStatusCode)429, true)));
            Assert.Fail("Pending: the 11th POST suggestion in a minute returns 429 with Retry-After");
        }
    }

    // AC7
    [TestFixture]
    public class GivenTheWriterFailsWithCategoryTransient : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: the fake writer's WriteAsync returns a failure with category Transient.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs502WithCategoryTransient()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That((response.StatusCode, CategoryOf(response)), Is.EqualTo((HttpStatusCode.BadGateway, "Transient")));
            Assert.Fail("Pending: a provider failure returns 502 with its category");
        }
    }

    // AC8
    [TestFixture]
    public class GivenTheWriterFailsWithCategoryAuthentication : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: the fake writer fails with category Authentication and details "invalid api key";
            // a capturing ILoggerProvider is registered on the test server.
        }

        [Test]
        [Ignore("Pending")]
        public void TheErrorsDetailsAreLogged()
        {
            // await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That(capturedLogMessages, Has.Some.Contains("invalid api key"));
            Assert.Fail("Pending: Authentication provider errors are logged with their details");
        }
    }

    // AC9
    [TestFixture]
    public class GivenAWriterThatHasNotAnsweredAfter60Seconds : SuggestFixTestServer
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            // T14: the fake writer waits on its cancellation token; the 60-second timeout comes from a
            // TimeProvider (or an option) the test can move on, so the spec doesn't wait a minute.
        }

        [Test]
        [Ignore("Pending")]
        public void TheResponseIs502WithCategoryTransient()
        {
            // var response = await Client.PostAsJsonAsync(SuggestionUrl, requestForTitle);
            // Assert.That((response.StatusCode, CategoryOf(response)), Is.EqualTo((HttpStatusCode.BadGateway, "Transient")));
            Assert.Fail("Pending: a request gives up after 60 seconds with 502 Transient");
        }
    }
}
