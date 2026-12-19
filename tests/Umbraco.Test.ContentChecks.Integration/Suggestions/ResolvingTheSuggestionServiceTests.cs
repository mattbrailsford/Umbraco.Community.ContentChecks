// SF3 AC1 -- the suggestion service is wired into Core
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// <c>IContentCheckSuggestionService</c> resolved from the booted test site, not built by hand.
/// </summary>
public class ResolvingTheSuggestionServiceTests
{
    private abstract class ResolvingScenario : SuggestionScenario
    {
        protected Attempt<ContentCheckSuggestionOutcome, ContentCheckSuggestionOperationStatus> Attempt { get; private set; }

        protected async Task SuggestAsync()
            => Attempt = await GetRequiredService<IContentCheckSuggestionService>()
                .SuggestAsync(Page, "title", [], string.Empty, null, null, [], CancellationToken.None);
    }

    [TestFixture]
    private class GivenAWriterRegisteredInTheSite : ResolvingScenario
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        private protected override IContentCheckSuggestionWriter? RegisteredWriter => _writer;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync();
        }

        [Test]
        public void TheOutcomeIsSuggested() => Assert.That(Attempt.Result.Status, Is.EqualTo(ContentCheckSuggestionStatus.Suggested));

        [Test]
        public void TheValueIsWhatThatWriterWrote() => Assert.That(Attempt.Result.Value, Is.EqualTo("A real title"));
    }

    [TestFixture]
    private class GivenNoWriterRegisteredInTheSite : ResolvingScenario
    {
        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await SuggestAsync();
        }

        [Test]
        public void TheServiceResolvesAndAnswersWriterUnavailable()
            => Assert.That(Attempt.Status, Is.EqualTo(ContentCheckSuggestionOperationStatus.WriterUnavailable));
    }

    // A site's own replacement of the resolution service is the one suggestions find problems with.
    [TestFixture]
    private class GivenASiteThatSwapsTheResolutionService : ResolvingScenario
    {
        private readonly ScriptedSuggestionWriter _writer = ScriptedSuggestionWriter.Writing("A real title");

        private protected override IContentCheckSuggestionWriter? RegisteredWriter => _writer;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync(title: string.Empty, RequiredProperty("title"));
            await StoreResultsAsync();
            CountingResolutionService.Calls = 0;
            await SuggestAsync();
        }

        [Test]
        public void TheSwappedServiceWasAsked() => Assert.That(CountingResolutionService.Calls, Is.GreaterThan(0));

        protected override void CustomTestSetup(IUmbracoBuilder builder)
        {
            base.CustomTestSetup(builder);
            CountingResolutionService.Calls = 0;
            builder.Services.AddSingleton(sp => new CountingResolutionService(sp.GetRequiredService<ContentCheckResolutionService>()));
            builder.Services.AddSingleton<IContentCheckResolutionService>(sp => sp.GetRequiredService<CountingResolutionService>());
        }
    }

    private sealed class CountingResolutionService(IContentCheckResolutionService inner) : IContentCheckResolutionService
    {
        public static int Calls { get; set; }

        public Task<IReadOnlyList<ContentCheckResolvedTarget>> ResolveAsync(
            IContent content, string? culture = null, string? segment = null, CancellationToken cancellationToken = default)
        {
            Calls++;
            return inner.ResolveAsync(content, culture, segment, cancellationToken);
        }
    }
}
