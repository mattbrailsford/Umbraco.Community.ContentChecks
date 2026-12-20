// SF5 — Ask for a suggestion over the API
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Builders.Extensions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Tests.Integration.Summary;
using Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Controllers;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// <c>POST suggestion</c> on <c>SuggestFixController</c>, called over HTTP on Umbraco's in-memory
/// test server. Reuses the check summary's test server: the same SQLite settings, the Web
/// assembly's controllers, the "Home" page with a Mandatory required-title check, and users with
/// Browse and/or Update on it. Each fixture registers its own scripted fake
/// <c>IContentCheckSuggestionWriter</c> (Core registers none).
/// </summary>
public class SuggestFixApiTests
{
    public abstract class SuggestFixTestServer : CheckSummaryAccessTests.CheckSummaryTestServer
    {
        protected static string SuggestionUrl => $"{ManagementApiRoot}/suggestion";

        /// <summary>Registers the fixture's fake writer, logger or clock on the test server.</summary>
        protected virtual void RegisterSuggestionServices(IServiceCollection services)
        {
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            base.ConfigureTestServices(services);
            RegisterSuggestionServices(services);
        }

        /// <summary>Makes "Home"'s title empty, so its Mandatory required-title check fails.</summary>
        protected void EmptyTheTitle()
        {
            var contentService = GetRequiredService<IContentService>();
            var page = contentService.GetById(Document.Key)!;
            page.SetValue("title", null);
            contentService.Save(page);
        }

        /// <summary>Runs every check on the saved page and stores the results, so the summary has rows.</summary>
        protected async Task StoreResultsAsync()
        {
            var page = GetRequiredService<IContentService>().GetById(Document.Key)!;
            var report = await GetRequiredService<IContentCheckEvaluationService>().EvaluateAsync(page);
            await GetRequiredService<IContentCheckResultService>().ReplaceForContentAsync(
                page.Key,
                null,
                null,
                report.Entries.Select(e => new ContentCheckStoredResult
                {
                    ContentKey = page.Key,
                    ContentStamp = report.ContentStamp,
                    Path = e.Path,
                    CheckTypeAlias = e.Entry.CheckTypeAlias,
                    CheckKey = e.Entry.CheckKey,
                    Result = e.Entry.Result,
                    RanAtUtc = DateTime.UtcNow,
                }).ToList());
        }

        /// <summary>The summary's Must fix places, as the editor's browser reads them.</summary>
        protected async Task<List<bool>> MustFixPlacesCanSuggestAsync()
        {
            using var body = JsonDocument.Parse(await Client.GetStringAsync(SummaryUrl(Document.Key)));
            return body.RootElement.GetProperty("mustFix").EnumerateArray()
                .SelectMany(row => row.GetProperty("places").EnumerateArray())
                .Select(place => place.GetProperty("canSuggest").GetBoolean())
                .ToList();
        }

        protected static object RequestFor(
            Guid contentKey,
            string propertyAlias = "title",
            object[]? path = null,
            object? rootValue = null,
            string[]? earlierSuggestions = null)
            => new
            {
                contentKey,
                culture = (string?)null,
                segment = (string?)null,
                propertyAlias,
                path = path ?? [],
                rootValue = rootValue ?? string.Empty,
                earlierSuggestions = earlierSuggestions ?? [],
            };

        protected Task<HttpResponseMessage> PostSuggestionAsync(object? request = null)
            => Client.PostAsJsonAsync(SuggestionUrl, request ?? RequestFor(Document.Key));

        protected static async Task<string?> JsonStringAsync(HttpResponseMessage response, string name)
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return json.RootElement.TryGetProperty(name, out var value) ? value.GetString() : null;
        }

        /// <summary>A saved page of its own type with one property, and a failing required check on it.</summary>
        protected async Task<IContent> CreatePageWithAsync(string alias, IDataType dataType, string editorAlias)
        {
            var pageType = new ContentTypeBuilder()
                .WithAlias(alias)
                .WithName(alias)
                .AddPropertyType()
                .WithAlias("field")
                .WithName("Field")
                .WithDataTypeId(dataType.Id)
                .WithPropertyEditorAlias(editorAlias)
                .WithValueStorageType(ValueStorageType.Ntext)
                .Done()
                .Build();
            var created = await GetRequiredService<IContentTypeService>().CreateAsync(pageType, Constants.Security.SuperUserKey);
            Assert.That(created.Success, Is.True, "Setup failed: the page type wasn't created.");

            await GetRequiredService<IContentCheckPolicyService>().SavePolicyAsync(new ContentCheckPolicy
            {
                Alias = $"{alias}-policy",
                Name = $"{alias} policy",
                ContentTypeKey = pageType.Key,
                Checks =
                [
                    new ContentCheckPolicyCheck
                    {
                        CheckTypeAlias = "required-property",
                        Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias = "field" }) },
                        RequirementLevel = RequirementLevel.Mandatory,
                    },
                ],
            });

            var page = new ContentBuilder().WithContentType(pageType).WithName(alias).Build();
            GetRequiredService<IContentService>().Save(page);
            return page;
        }

        protected async Task<IDataType> CreateDataTypeAsync(string editorAlias, string name, Dictionary<string, object>? configuration = null)
        {
            var dataType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[editorAlias],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                Name = name,
                ConfigurationData = configuration ?? [],
                DatabaseType = ValueStorageType.Ntext,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(dataType, Constants.Security.SuperUserKey);
            return dataType;
        }
    }

    /// <summary>Keeps every log message, formatted, so a spec can look for what was logged.</summary>
    private sealed class CapturedLogs
    {
        public ConcurrentQueue<string> Messages { get; } = new();
    }

    private sealed class CapturingLogger<T>(ConcurrentQueue<string> messages) : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => messages.Enqueue(formatter(state, exception));
    }

    /// <summary>A writer that never answers, until it is cancelled.</summary>
    private sealed class NeverAnsweringWriter : IContentCheckSuggestionWriter
    {
        public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(true);

        public async Task<ContentCheckSuggestionWriteResult> WriteAsync(
            ContentCheckSuggestionWriteRequest request, CancellationToken cancellationToken)
        {
            await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            throw new InvalidOperationException("Unreachable.");
        }

        public Task<string?> PlaceAsync(
            IContent page,
            string? rootValue,
            IReadOnlyList<ContentCheckLocationStep> path,
            string fieldAlias,
            string editorAlias,
            string value,
            string? culture,
            string? segment,
            CancellationToken cancellationToken)
            => Task.FromResult<string?>(value);
    }

    /// <summary>A clock whose timers run a thousand times faster, so a minute's timeout takes 60 ms.</summary>
    private sealed class FastTimerTimeProvider : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
            => base.CreateTimer(callback, state, Scale(dueTime), Scale(period));

        private static TimeSpan Scale(TimeSpan span) => span > TimeSpan.Zero ? span / 1000 : span;
    }

    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    public class GivenAnUpdaterAndAFieldWithAnOpenProblem : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs200WithStatusSuggested()
        {
            var response = await PostSuggestionAsync();
            Assert.That(
                (response.StatusCode, await JsonStringAsync(response, "status")),
                Is.EqualTo((HttpStatusCode.OK, "Suggested")),
                await response.Content.ReadAsStringAsync());
        }
    }

    // A Textbox value is text even when it is valid JSON: only Rich Text goes out as JSON.
    [TestFixture]
    public class GivenATextboxSuggestionThatIsValidJsonText : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("{\"a\":1}");

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheValueIsReturnedAsAString()
        {
            var response = await PostSuggestionAsync();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.That(json.RootElement.GetProperty("value").ValueKind, Is.EqualTo(JsonValueKind.String), json.RootElement.ToString());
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
        public async Task TheResponseIs403()
        {
            var response = await PostSuggestionAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        }
    }

    // R15 on the summary: the button is only offered to someone who may use it
    [TestFixture]
    public class GivenTheSummaryRequestedByAnUpdaterWithAWriter : SuggestFixTestServer
    {
        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(ScriptedSuggestionWriter.Writing("A real title"));

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await StoreResultsAsync();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheFailingPlaceCanBeSuggested()
            => Assert.That(await MustFixPlacesCanSuggestAsync(), Is.EqualTo(new[] { true }));
    }

    [TestFixture]
    public class GivenTheSummaryRequestedByABrowseOnlyUserWithAWriter : SuggestFixTestServer
    {
        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(ScriptedSuggestionWriter.Writing("A real title"));

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await StoreResultsAsync();
            await AuthenticateBrowseOnlyAsync();
        }

        [Test]
        public async Task NoPlaceCanBeSuggested()
        {
            var places = await MustFixPlacesCanSuggestAsync();
            Assert.That(places, Is.Not.Empty.And.All.False);
        }
    }

    // AC3
    [TestFixture]
    public class GivenAPathToABlockThatIsNotInRootValue : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");
        private IContent _blockPage = null!;

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            var noteType = new ContentTypeBuilder()
                .WithAlias("note")
                .WithName("Note")
                .WithIsElement(true)
                .AddPropertyType()
                .WithAlias("title")
                .WithName("Title")
                .WithDataTypeId(Constants.DataTypes.Textbox)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
                .Done()
                .Build();
            await GetRequiredService<IContentTypeService>().CreateAsync(noteType, Constants.Security.SuperUserKey);

            var blockList = await CreateDataTypeAsync(
                Constants.PropertyEditors.Aliases.BlockList,
                "Notes",
                new Dictionary<string, object>
                {
                    ["blocks"] = new BlockListConfiguration.BlockConfiguration[] { new() { ContentElementTypeKey = noteType.Key } },
                });
            _blockPage = await CreatePageWithAsync("blockPage", blockList, Constants.PropertyEditors.Aliases.BlockList);
        }

        [Test]
        public async Task TheResponseIs404()
        {
            var emptyBlockList = new JsonObject
            {
                ["layout"] = new JsonObject(),
                ["contentData"] = new JsonArray(),
                ["settingsData"] = new JsonArray(),
                ["expose"] = new JsonArray(),
            };
            var response = await PostSuggestionAsync(RequestFor(
                _blockPage.Key,
                path: [new { propertyAlias = "field", elementKey = Guid.NewGuid() }],
                rootValue: JsonSerializer.Deserialize<JsonElement>(emptyBlockList.ToJsonString())));

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound), await response.Content.ReadAsStringAsync());
        }
    }

    // AC4
    [TestFixture]
    public class GivenAFieldWhoseEditorIsAContentPicker : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");
        private IContent _pickerPage = null!;

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            await AuthenticateUpdaterAsync();

            var picker = await CreateDataTypeAsync(Constants.PropertyEditors.Aliases.ContentPicker, "Picker");
            _pickerPage = await CreatePageWithAsync("pickerPage", picker, Constants.PropertyEditors.Aliases.ContentPicker);
        }

        [Test]
        public async Task TheResponseIs400()
        {
            var response = await PostSuggestionAsync(RequestFor(_pickerPage.Key, propertyAlias: "field"));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        }
    }

    // AC5
    [TestFixture]
    public class GivenNoChatProfileIsFound : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        protected override void RegisterSuggestionServices(IServiceCollection services)
        {
            _writer.Available = false;
            services.AddSingleton<IContentCheckSuggestionWriter>(_writer);
        }

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs409()
        {
            var response = await PostSuggestionAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict), await response.Content.ReadAsStringAsync());
        }
    }

    // AC6
    [TestFixture]
    public class GivenAnEditorWhoMadeTenRequestsInTheLastMinute : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();

            for (var i = 0; i < 10; i++)
            {
                var response = await PostSuggestionAsync();
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"Setup failed: request {i + 1} wasn't allowed.");
            }
        }

        [Test]
        public async Task TheEleventhIs429WithARetryAfterHeader()
        {
            var response = await PostSuggestionAsync();
            Assert.That(
                (response.StatusCode, response.Headers.RetryAfter?.Delta?.TotalSeconds > 0),
                Is.EqualTo(((HttpStatusCode)429, true)));
        }
    }

    [TestFixture]
    public class GivenTheRateLimitIsReached : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
            for (var i = 0; i < 10; i++)
            {
                var response = await PostSuggestionAsync();
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), $"Request {i + 1} of 10 was refused.");
            }
        }

        [Test]
        public async Task TheSecondsAlsoComeInTheBody()
        {
            var response = await PostSuggestionAsync();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            var seconds = json.RootElement.TryGetProperty("retryAfterSeconds", out var value) ? value.GetInt32() : 0;
            Assert.That((response.StatusCode, seconds > 0), Is.EqualTo(((HttpStatusCode)429, true)));
        }
    }

    // AC7
    [TestFixture]
    public class GivenTheWriterFailsWithCategoryTransient : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Answering(
            ContentCheckSuggestionWriteResult.Failed(ContentCheckSuggestionFailureCategory.Transient, "socket closed"));

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs502WithCategoryTransient()
        {
            var response = await PostSuggestionAsync();
            Assert.That(
                (response.StatusCode, await JsonStringAsync(response, "category")),
                Is.EqualTo((HttpStatusCode.BadGateway, "Transient")));
        }

        [Test]
        public async Task TheProviderDetailsAreNotInTheResponse()
        {
            var response = await PostSuggestionAsync();
            Assert.That(await response.Content.ReadAsStringAsync(), Does.Not.Contain("socket closed"));
        }
    }

    // AC8
    [TestFixture]
    public class GivenTheWriterFailsWithCategoryAuthentication : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Answering(
            ContentCheckSuggestionWriteResult.Failed(ContentCheckSuggestionFailureCategory.Authentication, "invalid api key"));

        private readonly CapturedLogs _logs = new();

        protected override void RegisterSuggestionServices(IServiceCollection services)
        {
            services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

            // The test host swaps in its own logger factory after this runs, so a provider added to
            // logging would never be asked. The controller's own logger is replaced instead.
            services.AddSingleton<ILogger<SuggestFixController>>(new CapturingLogger<SuggestFixController>(_logs.Messages));
        }

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheErrorsDetailsAreLogged()
        {
            await PostSuggestionAsync();
            Assert.That(_logs.Messages, Has.Some.Contains("invalid api key"));
        }
    }

    // Size limits: the request drives paid AI calls
    [TestFixture]
    public class GivenARequestOverTheSizeLimits : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        protected override void RegisterSuggestionServices(IServiceCollection services)
            => services.AddSingleton<IContentCheckSuggestionWriter>(_writer);

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task ARootValueOver512KbIs400()
        {
            var response = await PostSuggestionAsync(RequestFor(Document.Key, rootValue: new string('x', (512 * 1024) + 1)));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        }

        [Test]
        public async Task SixEarlierSuggestionsIs400()
        {
            var response = await PostSuggestionAsync(RequestFor(Document.Key, earlierSuggestions: ["1", "2", "3", "4", "5", "6"]));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        }

        [Test]
        public async Task AnEarlierSuggestionOver20000CharactersIs400()
        {
            var response = await PostSuggestionAsync(RequestFor(Document.Key, earlierSuggestions: [new string('x', 20_001)]));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), await response.Content.ReadAsStringAsync());
        }

        [Test]
        public async Task ARequestOnTheLimitsIs200()
        {
            var response = await PostSuggestionAsync(RequestFor(
                Document.Key,
                rootValue: new string('x', 512 * 1024),
                earlierSuggestions: [new string('x', 20_000), "2", "3", "4", "5"]));
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), await response.Content.ReadAsStringAsync());
        }

        [Test]
        public async Task ARefusedRequestDoesNotReachTheWriter()
        {
            await PostSuggestionAsync(RequestFor(Document.Key, earlierSuggestions: ["1", "2", "3", "4", "5", "6"]));
            Assert.That(_writer.WriteCalls, Is.EqualTo(0));
        }
    }

    // An Unknown failure also needs an administrator
    [TestFixture]
    public class GivenTheWriterFailsWithCategoryUnknown : SuggestFixTestServer
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Answering(
            ContentCheckSuggestionWriteResult.Failed(ContentCheckSuggestionFailureCategory.Unknown, "no usable reply"));

        private readonly CapturedLogs _logs = new();

        protected override void RegisterSuggestionServices(IServiceCollection services)
        {
            services.AddSingleton<IContentCheckSuggestionWriter>(_writer);
            services.AddSingleton<ILogger<SuggestFixController>>(new CapturingLogger<SuggestFixController>(_logs.Messages));
        }

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheErrorsDetailsAreLogged()
        {
            await PostSuggestionAsync();
            Assert.That(_logs.Messages, Has.Some.Contains("no usable reply"));
        }
    }

    // AC9
    [TestFixture]
    public class GivenAWriterThatHasNotAnsweredAfter60Seconds : SuggestFixTestServer
    {
        protected override void RegisterSuggestionServices(IServiceCollection services)
        {
            services.AddSingleton<IContentCheckSuggestionWriter>(new NeverAnsweringWriter());

            // Timers run 1000 times faster, so "60 seconds" passes in 60 ms.
            services.AddSingleton<TimeProvider>(new FastTimerTimeProvider());
        }

        [SetUp]
        public async Task SetUp()
        {
            await CreateCheckedDocumentTypeAndDocumentAsync();
            EmptyTheTitle();
            await AuthenticateUpdaterAsync();
        }

        [Test]
        public async Task TheResponseIs502WithCategoryTransient()
        {
            var response = await PostSuggestionAsync();
            Assert.That(
                (response.StatusCode, await JsonStringAsync(response, "category")),
                Is.EqualTo((HttpStatusCode.BadGateway, "Transient")));
        }
    }
}
