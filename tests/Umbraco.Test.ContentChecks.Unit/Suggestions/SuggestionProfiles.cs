using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.Community.ContentChecks.AI.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// Builders for the Umbraco.AI profile service and the resolver under test.
/// </summary>
internal static class SuggestionProfiles
{
    public static AIProfile Profile(string alias, AICapability capability)
        => new() { Alias = alias, Name = alias, ConnectionId = Guid.NewGuid(), Capability = capability };

    public static Mock<IAIProfileService> With(params AIProfile[] profiles)
    {
        var service = new Mock<IAIProfileService>();
        foreach (var profile in profiles)
        {
            service.Setup(p => p.GetProfileByAliasAsync(profile.Alias, It.IsAny<CancellationToken>())).ReturnsAsync(profile);
        }

        return service;
    }

    public static SuggestionProfileResolver Resolver(
        Mock<IAIProfileService> profiles,
        string? profileAlias,
        Mock<ILogger<SuggestionProfileResolver>> logger,
        TimeProvider? timeProvider = null)
    {
        var options = new Mock<IOptionsMonitor<ContentChecksSuggestionOptions>>();
        options.Setup(o => o.CurrentValue).Returns(new ContentChecksSuggestionOptions { Profile = profileAlias });
        return new SuggestionProfileResolver(profiles.Object, options.Object, timeProvider ?? TimeProvider.System, logger.Object);
    }

    public static void VerifyWarning(Mock<ILogger<SuggestionProfileResolver>> logger, string alias)
        => logger.Verify(
            l => l.Log(
                LogLevel.Warning,
                It.IsAny<EventId>(),
                It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains(alias)),
                It.IsAny<Exception?>(),
                It.IsAny<Func<It.IsAnyType, Exception?, string>>()),
            Times.Once);
}
