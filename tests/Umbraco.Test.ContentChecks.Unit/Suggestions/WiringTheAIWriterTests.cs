// SF4 AC1/AC2 -- the AI suggestion writer is wired into the AI composer
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Chat;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.PropertyValueOperations.Transformers;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Community.ContentChecks.AI.Configuration;
using Umbraco.Community.ContentChecks.AI.Suggestions;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// What <c>AddContentChecksAI</c> registers for suggestions, resolved from a container that has
/// Umbraco.AI's services faked (the Integration project can't boot Umbraco.AI).
/// </summary>
[TestFixture]
public class WiringTheAIWriterTests
{
    private ServiceProvider _provider = null!;
    private Mock<IAIProfileService> _profiles = null!;

    [SetUp]
    public void SetUp()
    {
        _profiles = new Mock<IAIProfileService>();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_profiles.Object);
        services.AddSingleton(new Mock<IAIChatService>().Object);
        services.AddSingleton(new Mock<IAIPropertyValueDispatcher>().Object);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ContentChecks:Suggestions:Profile"] = "suggest-profile" })
            .Build();
        services.AddSingleton<IConfiguration>(config);

        var builder = new Mock<IUmbracoBuilder>();
        builder.SetupGet(b => b.Services).Returns(services);
        builder.SetupGet(b => b.Config).Returns(config);
        builder.Object.AddContentChecksAI();

        _provider = services.BuildServiceProvider();
    }

    [TearDown]
    public void TearDown() => _provider.Dispose();

    [Test]
    public void TheWriterInterfaceResolvesToTheAIWriter()
        => Assert.That(_provider.GetRequiredService<IContentCheckSuggestionWriter>(), Is.TypeOf<AIContentCheckSuggestionWriter>());

    [Test]
    public void TheWriterIsASingleton()
    {
        var first = _provider.GetRequiredService<IContentCheckSuggestionWriter>();
        var second = _provider.GetRequiredService<IContentCheckSuggestionWriter>();
        Assert.That(second, Is.SameAs(first));
    }

    [Test]
    public void TheRichTextTransformerResolves()
        => Assert.That(_provider.GetRequiredService<RichTextSimplifiedPropertyValueTransformer>(), Is.Not.Null);

    [Test]
    public void TheProfileSettingIsBoundFromTheSuggestionsSection()
        => Assert.That(_provider.GetRequiredService<IOptionsMonitor<ContentChecksSuggestionOptions>>().CurrentValue.Profile, Is.EqualTo("suggest-profile"));

    [Test]
    public async Task WithNoSuchProfileTheWriterIsUnavailable()
        => Assert.That(await _provider.GetRequiredService<IContentCheckSuggestionWriter>().IsAvailableAsync(CancellationToken.None), Is.False);
}
