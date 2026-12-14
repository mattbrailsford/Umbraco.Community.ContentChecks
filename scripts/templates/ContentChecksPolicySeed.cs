// ContentChecksPolicySeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On first startup it adds a content
// check policy to the Home document type, so the Checks tab on a Home page has failing results
// to show. It uses two Required property checks and needs no AI keys. It only runs once
// (tracked in Umbraco's key-value store), so deleting or changing the policy by hand sticks.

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
    IKeyValueService keyValueService,
    ILogger<ContentChecksPolicySeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string DoneKey = "ContentChecks.Demo.PolicySeeded";
    private const string HomeAlias = "home";
    private const string PolicyAlias = "demoHomePage";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is not null)
            {
                return;
            }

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
                                RequirementLevel.Mandatory),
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
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not seed the demo content check policy.");
        }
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
