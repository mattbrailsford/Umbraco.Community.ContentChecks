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
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Core.Topics.Headings;
using Umbraco.Community.ContentChecks.Core.Topics.Images;
using Umbraco.Community.ContentChecks.Core.Topics.Links;
using Umbraco.Community.ContentChecks.Core.Topics.LinkTargets;
using Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;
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
        // The built-in topics are also added explicitly below; the lazy collection builder
        // de-duplicates a type found both ways.
        builder.ContentChecks()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheck, ContentCheckAttribute>(cache: true));
        AddBuiltInChecks(builder);

        // Element sources are auto-discovered the same way, keyed by property-editor alias rather
        // than a Cost/Kind pair.
        builder.ContentCheckElementSources()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheckElementSource, ContentCheckElementSourceAttribute>(cache: true));

        // Criteria are discovered the same way. TypeLoader finds internal classes too; every
        // built-in criterion is also added explicitly with .Add<TCriterion>() below as a safe extra,
        // and the lazy collection builder de-duplicates a type found both ways.
        builder.ContentCheckCriteria()
            .Add(() => builder.TypeLoader.GetTypesWithAttribute<IContentCheckCriterion, ContentCheckCriterionAttribute>(cache: true));
        AddBuiltInCriteria(builder);

        builder.Services.AddSingleton<IContentCheckPolicyRepository, InMemoryContentCheckPolicyRepository>();
        builder.Services.AddSingleton<ContentCheckPolicyValidator>();
        builder.Services.AddSingleton<IContentCheckPolicyService, ContentCheckPolicyService>();

        builder.Services.AddSingleton<IGuardRepository, InMemoryGuardRepository>();
        builder.Services.AddSingleton<IGuardService, GuardService>();
        builder.Services.AddSingleton<ContentCheckGuardResolutionService>();
        builder.Services.AddSingleton<IGuardResolutionService>(sp => sp.GetRequiredService<ContentCheckGuardResolutionService>());
        builder.Services.AddSingleton<IGuardCoverage>(sp => sp.GetRequiredService<ContentCheckGuardResolutionService>());
        builder.Services.AddSingleton<IContentCheckPublishGateService, ContentCheckPublishGateService>();

        builder.Services.AddSingleton<ContentCheckResolutionService>();
        builder.Services.AddSingleton<IContentCheckResolutionService>(sp => sp.GetRequiredService<ContentCheckResolutionService>());
        builder.Services.AddSingleton<IContentCheckOverrideResolutionService>(sp => sp.GetRequiredService<ContentCheckResolutionService>());
        builder.Services.AddSingleton<IContentCheckEffectiveChecksService, ContentCheckEffectiveChecksService>();
        builder.Services.AddSingleton<IContentCheckEvaluationService, ContentCheckEvaluationService>();

        // Suggest a fix. Core registers no IContentCheckSuggestionWriter: the service takes one when a
        // site's own package adds it, and answers WriterUnavailable when none is.
        builder.Services.AddSingleton<ContentCheckFieldLocator>();
        builder.Services.AddSingleton<ContentCheckOpenProblemFinder>();
        builder.Services.AddSingleton<IContentCheckSuggestionService, ContentCheckSuggestionService>();
        builder.Services.AddSingleton<ContentCheckSuggestibility>();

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

    private static void AddBuiltInChecks(IUmbracoBuilder builder)
        => builder.ContentChecks()
            .Add<ImagesCheck>()
            .Add<HeadingsCheck>()
            .Add<LinksCheck>()
            .Add<SearchAppearanceCheck>()
            .Add<LinkTargetsCheck>()
            .Add<PlaceholderTextCheck>();

    private static void AddBuiltInCriteria(IUmbracoBuilder builder)
        => builder.ContentCheckCriteria()

            // Images
            .Add<AltPresentCriterion>()
            .Add<AltLengthCriterion>()
            .Add<AltNotFilenameCriterion>()
            .Add<AltNotPlaceholderCriterion>()
            .Add<AltNoPrefixCriterion>()
            .Add<AltRepeatedCriterion>()
            .Add<LinkedImageAltCriterion>()

            // Headings
            .Add<NotEmptyCriterion>()
            .Add<HeadingLengthCriterion>()
            .Add<NoSkippedLevelsCriterion>()
            .Add<HasH1Criterion>()
            .Add<SingleH1Criterion>()
            .Add<NoFakeHeadingsCriterion>()

            // Link text
            .Add<HasTextCriterion>()
            .Add<NotGenericCriterion>()
            .Add<NotTooLongCriterion>()
            .Add<DocumentTypeNamedCriterion>()
            .Add<SameTextSamePlaceCriterion>()
            .Add<NewWindowAnnouncedCriterion>()
            .Add<CrawlableCriterion>()

            // Search appearance
            .Add<TitlePresentCriterion>()
            .Add<TitleLengthCriterion>()
            .Add<TitleNotBoilerplateCriterion>()
            .Add<TitleNotRepetitiveCriterion>()
            .Add<DescriptionPresentCriterion>()
            .Add<DescriptionLengthCriterion>()
            .Add<NotHiddenCriterion>()
            .Add<CanonicalPointsHereCriterion>()

            // Broken links
            .Add<TargetExistsCriterion>()
            .Add<TargetPublishedCriterion>()
            .Add<TargetNotTrashedCriterion>()

            // Leftover placeholder text
            .Add<NoPlaceholderCriterion>();
}
