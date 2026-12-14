using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Community.WorktreeDevPort;

namespace Umbraco.Community.ContentChecks.DemoSite;

/// <summary>
/// Sets Umbraco's application URL to this worktree's dev port. Without an explicit URL, Umbraco
/// leaves it unset outside of a real request, and markup checks (which fetch the rendered page
/// over HTTP) fail with "Connection refused (localhost:80)".
/// </summary>
public class WorktreeApplicationUrlComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.AddOptions<WebRoutingSettings>()
            .PostConfigure<IHostEnvironment>((settings, env) =>
            {
                if (env.IsDevelopment() && string.IsNullOrEmpty(settings.UmbracoApplicationUrl))
                {
                    settings.UmbracoApplicationUrl = $"https://localhost:{WorktreeDevPortKestrelConfiguration.GetOrAssignPort()}";
                }
            });
    }
}
