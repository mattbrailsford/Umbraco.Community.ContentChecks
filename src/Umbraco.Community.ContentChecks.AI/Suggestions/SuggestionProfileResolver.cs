using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.Cms.Core;

namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// Works out which chat profile writes suggestions, and whether there is one.
/// </summary>
internal sealed class SuggestionProfileResolver
{
    private readonly IAIProfileService _profileService;
    private readonly IOptionsMonitor<ContentChecksSuggestionOptions> _options;
    private readonly ILogger<SuggestionProfileResolver> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="SuggestionProfileResolver"/> class.
    /// </summary>
    /// <param name="profileService">Umbraco.AI's profile service.</param>
    /// <param name="options">The suggestion settings.</param>
    /// <param name="logger">The logger.</param>
    public SuggestionProfileResolver(
        IAIProfileService profileService,
        IOptionsMonitor<ContentChecksSuggestionOptions> options,
        ILogger<SuggestionProfileResolver> logger)
    {
        _profileService = profileService;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Resolves the profile to write with.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>
    /// A successful attempt holding the configured profile alias, or null when Umbraco.AI's default chat
    /// profile is to be used (the call is then made without a profile). A failed attempt when no chat
    /// profile can be found.
    /// </returns>
    public async Task<Attempt<string?>> ResolveProfileAliasAsync(CancellationToken cancellationToken)
    {
        var alias = _options.CurrentValue.Profile;
        if (string.IsNullOrWhiteSpace(alias))
        {
            var hasDefault = await _profileService.HasDefaultProfileAsync(AICapability.Chat, cancellationToken);
            return hasDefault ? Attempt<string?>.Succeed(null) : Attempt<string?>.Fail();
        }

        var profile = await _profileService.GetProfileByAliasAsync(alias, cancellationToken);
        if (profile is null)
        {
            _logger.LogWarning(
                "Content check suggestions are off: the AI profile '{ProfileAlias}' in {Section}:Profile does not exist.",
                alias,
                ContentChecksSuggestionOptions.SectionName);
            return Attempt<string?>.Fail();
        }

        if (profile.Capability != AICapability.Chat)
        {
            _logger.LogWarning(
                "Content check suggestions are off: the AI profile '{ProfileAlias}' in {Section}:Profile is a {Capability} profile, not a Chat profile.",
                alias,
                ContentChecksSuggestionOptions.SectionName,
                profile.Capability);
            return Attempt<string?>.Fail();
        }

        return Attempt<string?>.Succeed(profile.Alias);
    }
}
