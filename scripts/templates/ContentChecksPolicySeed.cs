// ContentChecksPolicySeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On first startup it adds a content
// check policy to the Home document type, so the Checks tab on a Home page has failing results
// to show. It uses two Recommended property checks, an AI rubric check that Home's content
// fails (it judges with the decision profile ContentChecksAISeedData.cs seeds, so it needs the AI
// keys to run), and the six topic checks. Nothing is Mandatory, because a failing Mandatory check
// skips the paid (Metered) checks, and Home's empty meta description would hide the AI rubric. Each part runs once (tracked in Umbraco's
// key-value store), so deleting or changing the policy by hand sticks.

using Umbraco.AI.Core.Profiles;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksPolicySeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksPolicySeedHandler>();
}

public class ContentChecksPolicySeedHandler(
    IContentTypeService contentTypeService,
    IContentCheckPolicyService policyService,
    IAIProfileService profileService,
    IKeyValueService keyValueService,
    ILogger<ContentChecksPolicySeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string DoneKey = "ContentChecks.Demo.PolicySeeded";
    private const string HomeAlias = "home";
    private const string RubricDoneKey = "ContentChecks.Demo.PolicyRubricSeeded";
    private const string TopicsDoneKey = "ContentChecks.Demo.PolicyTopicsSeeded";
    private static readonly string[] TopicCheckAliases =
    [
        "images",
        "headings",
        "links",
        "search-appearance",
        "link-targets",
        "placeholder-text",
    ];

    private const string PolicyAlias = "demoHomePage";
    private const string DecisionProfileAlias = "typesafe-decision";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is null)
            {
                await SeedPolicyAsync(ct);
            }

            if (keyValueService.GetValue(RubricDoneKey) is null)
            {
                await SeedRubricCheckAsync(ct);
            }

            if (keyValueService.GetValue(TopicsDoneKey) is null)
            {
                await SeedTopicChecksAsync(ct);
            }
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the demo content check policy.");
        }
    }

    private async Task SeedPolicyAsync(CancellationToken ct)
    {
        if (await policyService.GetPolicyByAliasAsync(PolicyAlias, ct) is null)
        {
            var home = contentTypeService.Get(HomeAlias);
            if (home is null)
            {
                logger.LogWarning("Could not seed the demo content check policy: no '{Alias}' document type.", HomeAlias);
                return;
            }

            await policyService.SavePolicyAsync(
                new ContentCheckPolicy
                {
                    Alias = PolicyAlias,
                    Name = "Home page",
                    ContentTypeKey = home.Key,
                    Checks =
                    [
                        RequiredProperty(
                            "Meta description required",
                            "metaDescription",
                            RequirementLevel.Recommended),
                        RequiredProperty(
                            "Meta keywords recommended",
                            "metaKeywords",
                            RequirementLevel.Recommended),
                    ],
                },
                ct);

            logger.LogInformation("Seeded the demo content check policy for the Home page.");
        }

        keyValueService.SetValue(DoneKey, "true");
    }

    // Adds the AI rubric check to the Home policy. It has its own done key so a demo database
    // that was seeded before it existed still gets it. "Instruction for editors" is left empty
    // on purpose, so the generic fallback line shows.
    private async Task SeedRubricCheckAsync(CancellationToken ct)
    {
        var policy = await policyService.GetPolicyByAliasAsync(PolicyAlias, ct);
        if (policy is null)
        {
            // Nothing to add to (deleted by hand, or the first seed hasn't run); try again next start.
            return;
        }

        var profile = await profileService.GetProfileByAliasAsync(DecisionProfileAlias, ct);
        if (profile is null)
        {
            logger.LogWarning("Could not seed the demo rubric check: no '{Alias}' AI profile yet.", DecisionProfileAlias);
            return;
        }

        policy.Checks =
        [
            .. policy.Checks,
            new ContentCheckPolicyCheck
            {
                CheckTypeAlias = "rubric",
                Name = "Pricing in plain numbers",
                RequirementLevel = RequirementLevel.Recommended,
                Config = new ContentCheckConfig
                {
                    Config = System.Text.Json.JsonSerializer.SerializeToElement(new
                    {
                        propertyAlias = "title",
                        rubric = "The page explains our pricing in plain numbers.",
                        threshold = 0.7,
                        profileId = profile.Id,
                    }),
                },
            },
        ];
        await policyService.SavePolicyAsync(policy, ct);

        keyValueService.SetValue(RubricDoneKey, "true");
        logger.LogInformation("Seeded the demo AI rubric check on the Home page policy.");
    }

    // Adds the six topic checks to the Home policy, each Recommended with default config, skipping
    // any the policy already has. Its own done key so an already-seeded demo database gets them too.
    private async Task SeedTopicChecksAsync(CancellationToken ct)
    {
        var policy = await policyService.GetPolicyByAliasAsync(PolicyAlias, ct);
        if (policy is null)
        {
            // Nothing to add to; try again next start.
            return;
        }

        // A demo database seeded earlier still has "Meta description required" as Mandatory, which
        // would stop the other checks running on Home; lower it so they all run.
        foreach (var check in policy.Checks.Where(c =>
            c.CheckTypeAlias == "required-property"
            && c.RequirementLevel == RequirementLevel.Mandatory
            && c.Config.Config?.TryGetProperty("propertyAlias", out var alias) == true
            && alias.GetString() == "metaDescription"))
        {
            check.RequirementLevel = RequirementLevel.Recommended;
        }

        var existing = policy.Checks.Select(c => c.CheckTypeAlias).ToHashSet();
        policy.Checks =
        [
            .. policy.Checks,
            .. TopicCheckAliases
                .Where(alias => !existing.Contains(alias))
                .Select(alias => new ContentCheckPolicyCheck
                {
                    CheckTypeAlias = alias,
                    RequirementLevel = RequirementLevel.Recommended,
                    NotEvaluatedPolicy = ContentCheckNotEvaluatedPolicy.FailOpen,
                }),
        ];
        await policyService.SavePolicyAsync(policy, ct);

        keyValueService.SetValue(TopicsDoneKey, "true");
        logger.LogInformation("Seeded the demo topic checks on the Home page policy.");
    }

    private static ContentCheckPolicyCheck RequiredProperty(string name, string propertyAlias, RequirementLevel level)
        => new()
        {
            CheckTypeAlias = "required-property",
            Name = name,
            RequirementLevel = level,
            Config = new ContentCheckConfig
            {
                Config = System.Text.Json.JsonSerializer.SerializeToElement(new { propertyAlias }),
            },
        };
}
