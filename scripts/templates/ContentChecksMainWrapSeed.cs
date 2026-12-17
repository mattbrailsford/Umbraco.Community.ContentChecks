// ContentChecksMainWrapSeed.cs
//
// Copied into the demo site by scripts/install-demo-site.*. On startup it wraps the Clean
// layout's @RenderBody() in <main>. The layout has none, so markup checks could only attribute
// findings by matching fields, not by the content area. The layout is a template that Clean's
// package migration creates on first startup, so this runs once the application has started
// (after that migration). It is idempotent: once the layout has <main> it does nothing.

using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Community.ContentChecks.DemoSite;

public class ContentChecksMainWrapSeedComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
        => builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, ContentChecksMainWrapSeedHandler>();
}

public class ContentChecksMainWrapSeedHandler(
    ITemplateService templateService,
    ILogger<ContentChecksMainWrapSeedHandler> logger)
    : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private const string LayoutAlias = "master";
    private const string RenderBody = "@RenderBody()";

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken ct)
    {
        try
        {
            var template = await templateService.GetAsync(LayoutAlias);
            if (template is null)
            {
                logger.LogWarning("Could not wrap the layout body in <main>: no '{Alias}' template.", LayoutAlias);
                return;
            }

            var content = template.Content ?? string.Empty;
            if (content.Contains("<main", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var first = content.IndexOf(RenderBody, StringComparison.Ordinal);
            if (first < 0 || content.IndexOf(RenderBody, first + RenderBody.Length, StringComparison.Ordinal) >= 0)
            {
                logger.LogError("Could not wrap the layout body in <main>: expected exactly one {RenderBody} in the '{Alias}' template.", RenderBody, LayoutAlias);
                return;
            }

            template.Content = content.Replace(RenderBody, "<main>\n        @RenderBody()\n    </main>", StringComparison.Ordinal);
            var result = await templateService.UpdateAsync(template, Constants.Security.SuperUserKey);
            if (!result.Success)
            {
                logger.LogError("Could not wrap the layout body in <main>: {Status}.", result.Status);
                return;
            }

            logger.LogInformation("Wrapped the '{Alias}' layout body in <main>.", LayoutAlias);
        }
        catch (Exception ex)
        {
            // Demo convenience only: never stop the site from starting.
            logger.LogWarning(ex, "Could not wrap the layout body in <main>.");
        }
    }
}
