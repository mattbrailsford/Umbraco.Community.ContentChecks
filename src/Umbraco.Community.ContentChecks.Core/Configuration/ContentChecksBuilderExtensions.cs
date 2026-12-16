using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

namespace Umbraco.Community.ContentChecks.Extensions;

/// <summary>
/// Extension methods for <see cref="IUmbracoBuilder"/> for Content Checks registration.
/// </summary>
public static class ContentChecksBuilderExtensions
{
    /// <summary>
    /// Gets the check collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The check collection builder.</returns>
    /// <remarks>
    /// Use this to add or exclude checks from the collection. Example:
    /// <code>
    /// builder.ContentChecks()
    ///     .Add&lt;MyCustomCheck&gt;()
    ///     .Exclude&lt;SomeUnwantedCheck&gt;();
    /// </code>
    /// </remarks>
    public static ContentCheckCollectionBuilder ContentChecks(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<ContentCheckCollectionBuilder>();

    /// <summary>
    /// Gets the element source collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The element source collection builder.</returns>
    public static ContentCheckElementSourceCollectionBuilder ContentCheckElementSources(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<ContentCheckElementSourceCollectionBuilder>();

    /// <summary>
    /// Gets the criterion collection builder.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The criterion collection builder.</returns>
    internal static ContentCheckCriterionCollectionBuilder ContentCheckCriteria(this IUmbracoBuilder builder)
        => builder.WithCollectionBuilder<ContentCheckCriterionCollectionBuilder>();

    /// <summary>
    /// Registers Content Checks' core services: the config schema infrastructure, the result
    /// cache, the runner, auto-discovered check types, policy CRUD, element sources, and the
    /// resolution/effective-checks services.
    /// </summary>
    /// <param name="builder">The Umbraco builder.</param>
    /// <returns>The builder, for chaining.</returns>
    public static IUmbracoBuilder AddContentChecks(this IUmbracoBuilder builder)
    {
        builder.Services.AddSingleton<IContentCheckConfigSchemaBuilder, ContentCheckConfigSchemaBuilder>();
        builder.Services.AddSingleton<IContentCheckConfigResolver, ContentCheckConfigResolver>();
        builder.Services.AddSingleton<IContentCheckInfrastructure, ContentCheckInfrastructure>();
        builder.Services.AddOptions<ContentCheckPhraseListOptions>().Bind(builder.Config.GetSection(ContentCheckPhraseListOptions.SectionName));
        builder.Services.AddSingleton<IContentCheckPhraseLists, ContentCheckPhraseLists>();
        builder.Services.AddSingleton<IContentCheckSiteNameProvider, PublishedContentSiteNameProvider>();
        builder.Services.AddSingleton<IContentCheckResultCache, InMemoryContentCheckResultCache>();
        builder.Services.AddSingleton<IContentCheckResultRepository, InMemoryContentCheckResultRepository>();
        builder.Services.AddSingleton<ContentCheckResultService>();
        builder.Services.AddSingleton<IContentCheckResultService>(sp => sp.GetRequiredService<ContentCheckResultService>());
        builder.Services.AddSingleton<IContentCheckResultMaintenance>(sp => sp.GetRequiredService<ContentCheckResultService>());
        builder.AddNotificationAsyncHandler<LanguageDeletedNotification, LanguageDeletedResultsHandler>();
        builder.AddNotificationAsyncHandler<ContentDeletedNotification, ContentDeletedResultsHandler>();
        builder.Services.AddSingleton<IContentCheckRunner, ContentCheckRunner>();
        builder.Services.AddSingleton<ContentCheckFieldReader>();
        builder.Services.AddSingleton<IContentCheckAttributionBuilder, ContentCheckAttributionBuilder>();

        // Check types are auto-discovered via [ContentCheck] + IDiscoverable -- not
        // OrderedCollectionBuilder, which is for middleware pipelines, a different shape of problem.
        builder.ContentChecks()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheck, ContentCheckAttribute>(cache: true));

        // Element sources are auto-discovered the same way, keyed by property-editor alias rather
        // than a Cost/Kind pair.
        builder.ContentCheckElementSources()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheckElementSource, ContentCheckElementSourceAttribute>(cache: true));

        // Criteria are discovered the same way. TypeLoader discovery of internal classes isn't
        // proven, so each built-in criterion is also added here explicitly with
        // .Add<TCriterion>() as its topic is built.
        builder.ContentCheckCriteria()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheckCriterion, ContentCheckCriterionAttribute>(cache: true));

        builder.Services.AddSingleton<IContentCheckPolicyRepository, InMemoryContentCheckPolicyRepository>();
        builder.Services.AddSingleton<IContentCheckPolicyService, ContentCheckPolicyService>();

        builder.Services.AddSingleton<IGuardRepository, InMemoryGuardRepository>();
        builder.Services.AddSingleton<IGuardService, GuardService>();
        builder.Services.AddSingleton<ContentCheckGuardResolutionService>();
        builder.Services.AddSingleton<IGuardResolutionService>(sp => sp.GetRequiredService<ContentCheckGuardResolutionService>());
        builder.Services.AddSingleton<IGuardCoverage>(sp => sp.GetRequiredService<ContentCheckGuardResolutionService>());
        builder.Services.AddSingleton<IContentCheckPublishGateService, ContentCheckPublishGateService>();

        builder.Services.AddSingleton<IContentCheckResolutionService, ContentCheckResolutionService>();
        builder.Services.AddSingleton<IContentCheckEffectiveChecksService, ContentCheckEffectiveChecksService>();
        builder.Services.AddSingleton<IContentCheckEvaluationService, ContentCheckEvaluationService>();

        // Groundwork for markup-based checks -- the
        // IContentCheck/IMarkupContentCheck contract split itself isn't built yet, but the
        // provider that will serve it is: resolve the content's URL, mint a preview credential
        // (see IContentCheckPreviewCredentialMinter's remarks for why that's its own seam), fetch
        // over HTTP. DI-replaceable -- a site swaps the whole registration for a headless frontend.
        builder.Services.AddSingleton<IContentCheckPreviewCredentialMinter, PreviewTokenCredentialMinter>();
        builder.Services.AddHttpClient(HttpContentCheckMarkupProvider.HttpClientName);
        builder.Services.AddSingleton<IContentCheckMarkupProvider, HttpContentCheckMarkupProvider>();

        return builder;
    }
}
