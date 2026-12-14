// ContentChecksAISeedData.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On startup it adds the Umbraco.AI
// setup Content Checks needs, if it's missing:
// - an Anthropic connection and chat profile (the default chat profile), for the Copilot agent
// - a TypeSafe connection and decision profile (the default decision profile), for the AI rubric
//   check, which uses the Decision API and so needs a decision provider, not a chat model
// - a "Content Checks Assistant" Copilot agent that can run content checks
//
// API keys stay in .NET user secrets, never in this file. The demo site uses the same
// UserSecretsId as the Umbraco.AI demo, so keys already saved there are picked up:
//     dotnet user-secrets set "Umbraco:AI:Secrets:AnthropicApiKey" "<key>" --id d4e8f2a1-6b3c-4e5f-9a8b-7c2d1e4f3a6b
//     dotnet user-secrets set "Umbraco:AI:Secrets:TypeSafeApiKey" "<key>" --id d4e8f2a1-6b3c-4e5f-9a8b-7c2d1e4f3a6b
//
// Each item is looked up by alias and only created when missing, so it's safe on every start
// and leaves anything you changed by hand alone.

using Umbraco.AI.Agent.Core.Agents;
using Umbraco.AI.Anthropic;
using Umbraco.AI.Core.Connections;
using Umbraco.AI.Core.Models;
using Umbraco.AI.Core.Profiles;
using Umbraco.AI.Core.Settings;
using Umbraco.AI.Core.Tools.Scopes;
using Umbraco.AI.TypeSafe;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksAISeedDataComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksAISeedDataHandler>();
}

public class ContentChecksAISeedDataHandler(
    IAIConnectionService connectionService,
    IAIProfileService profileService,
    IAISettingsService settingsService,
    IAIAgentService agentService,
    AIToolScopeCollection toolScopes,
    ILogger<ContentChecksAISeedDataHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string AnthropicChatModel = "claude-sonnet-5-5";
    private const string TypeSafeDecisionModel = "jev-latest";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            var anthropic = await EnsureConnectionAsync(
                "anthropic",
                "Anthropic",
                "anthropic",
                new AnthropicProviderSettings { ApiKey = "$Umbraco:AI:Secrets:AnthropicApiKey" },
                ct);

            var typeSafe = await EnsureConnectionAsync(
                "typesafe-decision",
                "TypeSafe (Decision)",
                "typesafe",
                new TypeSafeProviderSettings { ApiKey = "$Umbraco:AI:Secrets:TypeSafeApiKey" },
                ct);

            var chatProfile = await EnsureProfileAsync(
                "anthropic",
                "Anthropic",
                AICapability.Chat,
                anthropic,
                new AIModelRef("anthropic", AnthropicChatModel),
                new AIChatProfileSettings(),
                ct);

            var decisionProfile = await EnsureProfileAsync(
                "typesafe-decision",
                "TypeSafe Decision",
                AICapability.Decision,
                typeSafe,
                new AIModelRef("typesafe", TypeSafeDecisionModel),
                new AIDecisionProfileSettings(),
                ct);

            // Only fill empty defaults, so a default picked by hand is kept.
            var settings = await settingsService.GetSettingsAsync(ct);
            var changed = false;
            if (settings.DefaultChatProfileId is null)
            {
                settings.DefaultChatProfileId = chatProfile.Id;
                changed = true;
            }

            if (settings.DefaultDecisionProfileId is null)
            {
                settings.DefaultDecisionProfileId = decisionProfile.Id;
                changed = true;
            }

            if (changed)
            {
                await settingsService.SaveSettingsAsync(settings, ct);
            }

            await EnsureAgentAsync(chatProfile, ct);
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the Content Checks AI demo setup.");
        }
    }

    private async Task<AIConnection> EnsureConnectionAsync(
        string alias, string name, string providerId, object settings, CancellationToken ct)
    {
        var existing = await connectionService.GetConnectionByAliasAsync(alias, ct);
        if (existing is not null)
        {
            return existing;
        }

        logger.LogInformation("Seeding AI connection '{Alias}'.", alias);

        // The $-prefixed key is read from configuration (user secrets) when the connection is used.
        return await connectionService.SaveConnectionAsync(
            new AIConnection
            {
                Alias = alias,
                Name = name,
                ProviderId = providerId,
                Settings = settings,
                IsActive = true,
            },
            ct);
    }

    private async Task<AIProfile> EnsureProfileAsync(
        string alias,
        string name,
        AICapability capability,
        AIConnection connection,
        AIModelRef model,
        IAIProfileSettings settings,
        CancellationToken ct)
    {
        var existing = await profileService.GetProfileByAliasAsync(alias, ct);
        if (existing is not null)
        {
            return existing;
        }

        logger.LogInformation("Seeding AI profile '{Alias}'.", alias);

        return await profileService.SaveProfileAsync(
            new AIProfile
            {
                Alias = alias,
                Name = name,
                Capability = capability,
                ConnectionId = connection.Id,
                Model = model,
                Settings = settings,
            },
            ct);
    }

    private async Task EnsureAgentAsync(AIProfile chatProfile, CancellationToken ct)
    {
        const string alias = "content-checks-assistant";
        if (await agentService.GetAgentByAliasAsync(alias, ct) is not null)
        {
            return;
        }

        logger.LogInformation("Seeding AI agent '{Alias}'.", alias);

        await agentService.SaveAgentAsync(
            new AIAgent
            {
                Alias = alias,
                Name = "Content Checks Assistant",
                Description = "Edits content and runs Content Checks on it.",
                ProfileId = chatProfile.Id,
                SurfaceIds = ["copilot-workspace"],
                Config = new AIStandardAgentConfig
                {
                    Instructions = "You are a friendly Umbraco assistant. After you change content, run its content checks and fix what fails.",
                    AllowedToolScopeIds = toolScopes.Select(s => s.Id).ToList(),
                },
                IsActive = true,
            },
            ct);
    }
}
