// ContentChecksAdminSectionSeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On first startup it gives the
// Administrators group the Content Checks section, which a fresh install doesn't grant.
// It only runs once (tracked in Umbraco's key-value store), so taking the section away again
// by hand sticks.

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksAdminSectionSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksAdminSectionSeedHandler>();
}

public class ContentChecksAdminSectionSeedHandler(
    IUserGroupService userGroupService,
    IKeyValueService keyValueService,
    ILogger<ContentChecksAdminSectionSeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    // Must match ContentChecksConstants.Sections.ContentChecks in the package.
    private const string SectionAlias = "contentChecks";
    private const string DoneKey = "ContentChecks.Demo.AdminSectionSeeded";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            if (keyValueService.GetValue(DoneKey) is not null)
            {
                return;
            }

            var admin = await userGroupService.GetAsync(Constants.Security.AdminGroupAlias);
            if (admin is null)
            {
                return;
            }

            if (!admin.AllowedSections.Contains(SectionAlias))
            {
                admin.AddAllowedSection(SectionAlias);
                var result = await userGroupService.UpdateAsync(admin, Constants.Security.SuperUserKey);
                if (!result.Success)
                {
                    logger.LogWarning("Could not give Administrators the Content Checks section: {Status}.", result.Status);
                    return;
                }

                logger.LogInformation("Gave Administrators the Content Checks section.");
            }

            keyValueService.SetValue(DoneKey, "true");
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not give Administrators the Content Checks section.");
        }
    }
}
