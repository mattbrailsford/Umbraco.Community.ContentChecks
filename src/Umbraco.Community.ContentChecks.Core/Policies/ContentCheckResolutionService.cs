using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Extensions;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Default implementation of <see cref="IContentCheckResolutionService"/>. Three responsibilities:
/// direct match, composition match (transitive — <see cref="IContentTypeComposition.CompositionKeys"/>
/// already walks the graph), and cascading match through every element-holding property, to any
/// depth, via the registered <see cref="IContentCheckElementSource"/>s. A nested element's start-node
/// filter is always checked against the *root* item's own location — a nested element has no
/// location of its own.
/// </summary>
internal sealed class ContentCheckResolutionService : IContentCheckResolutionService
{
    private readonly IContentCheckPolicyService _policyService;
    private readonly ContentCheckCollection _checks;
    private readonly ContentCheckElementSourceCollection _elementSources;
    private readonly IContentTypeService _contentTypeService;
    private readonly IEntityService _entityService;
    private readonly ILanguageService _languageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckResolutionService"/> class.
    /// </summary>
    /// <param name="policyService">Looks up policies by content type key.</param>
    /// <param name="checks">The registered check types, to resolve a check's check type alias.</param>
    /// <param name="elementSources">The registered element sources, for cascading.</param>
    /// <param name="contentTypeService">Resolves content types and their composition graph.</param>
    /// <param name="entityService">Resolves a start node key to its path id.</param>
    /// <param name="languageService">Gives the default language, read when no culture is requested.</param>
    public ContentCheckResolutionService(
        IContentCheckPolicyService policyService,
        ContentCheckCollection checks,
        ContentCheckElementSourceCollection elementSources,
        IContentTypeService contentTypeService,
        IEntityService entityService,
        ILanguageService languageService)
    {
        _languageService = languageService;
        _policyService = policyService;
        _checks = checks;
        _elementSources = elementSources;
        _contentTypeService = contentTypeService;
        _entityService = entityService;
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentCheckResolvedTarget>> ResolveAsync(
        IContent content,
        string? culture = null,
        string? segment = null,
        CancellationToken cancellationToken = default)
        => ResolveWithOverrideAsync(content, valueOverride: null, culture, segment, cancellationToken);

    /// <summary>
    /// Resolves like <see cref="ResolveAsync(IContent, string?, string?, CancellationToken)"/>, but reads
    /// <paramref name="valueOverride"/> in place of the saved value of one top-level property: for
    /// the root snapshot, and for the blocks cascaded from the new value. Every snapshot reports no
    /// content stamp, so the result cache is skipped. Reads and writes no stored result.
    /// </summary>
    /// <param name="content">The saved page.</param>
    /// <param name="valueOverride">The trial value, or null to resolve the saved page as it is.</param>
    /// <param name="culture">The culture to resolve for, or null.</param>
    /// <param name="segment">The segment to resolve for, or null.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    /// <returns>The resolved targets.</returns>
    internal async Task<IReadOnlyList<ContentCheckResolvedTarget>> ResolveWithOverrideAsync(
        IContent content,
        ContentCheckValueOverride? valueOverride,
        string? culture = null,
        string? segment = null,
        CancellationToken cancellationToken = default)
    {
        var isTrial = valueOverride is not null;
        var results = new List<ContentCheckResolvedTarget>();

        // Only needed to read a culture-variant nested value when no culture was requested.
        var defaultCulture = culture is null ? await _languageService.GetDefaultIsoCodeAsync() : null;

        // Scoped to this one call: a page with twenty instances of the same element type (or a
        // policy revisiting the same content type via several nested paths) would otherwise repeat
        // the same content-type/policy/start-node lookups once per instance.
        var cache = new ResolutionCache();

        var rootContentType = await GetContentTypeAsync(content.ContentType.Key, cache);
        if (rootContentType is null)
        {
            return results;
        }

        var rootPolicies = await GetMatchingPoliciesAsync(rootContentType.Key, rootContentType.CompositionKeys(), content, cache, cancellationToken);
        var rootMatches = BuildPolicyMatches(rootPolicies, rootContentType.Key, cascading: false);
        if (rootMatches.Count > 0)
        {
            results.Add(new ContentCheckResolvedTarget
            {
                Snapshot = valueOverride is null
                    ? new ContentCheckSnapshot(content)
                    : new ContentCheckOverriddenSnapshot(content, valueOverride),
                PolicyMatches = rootMatches,
                Path = [],
            });
        }

        var rootProperties = content.Properties
            .Select(p =>
            {
                var wantedCulture = p.PropertyType.VariesByCulture() ? culture : null;
                var wantedSegment = p.PropertyType.VariesBySegment() ? segment : null;
                return (p.Alias,
                    PropertyEditorAlias: (string?)p.PropertyType.PropertyEditorAlias,
                    RawValue: (object?)(valueOverride is not null && valueOverride.AppliesTo(p.Alias, wantedCulture, wantedSegment)
                        ? valueOverride.Value
                        : content.GetValue<string>(p.Alias, wantedCulture, wantedSegment)));
            })
            .ToList();

        await CascadeAsync(rootProperties, content, culture, segment, defaultCulture, results, cache, isTrial, cancellationToken, path: []);

        return results;
    }

    private async Task CascadeAsync(
        IReadOnlyList<(string Alias, string? PropertyEditorAlias, object? RawValue)> properties,
        IContent rootContent,
        string? culture,
        string? segment,
        string? defaultCulture,
        List<ContentCheckResolvedTarget> results,
        ResolutionCache cache,
        bool isTrial,
        CancellationToken cancellationToken,
        IReadOnlyList<ContentCheckLocationStep> path)
    {
        foreach (var (alias, propertyEditorAlias, rawValue) in properties)
        {
            if (propertyEditorAlias is null)
            {
                continue;
            }

            var source = _elementSources.FindByPropertyEditorAlias(propertyEditorAlias);
            if (source is null)
            {
                continue;
            }

            var index = 0;
            foreach (var instance in source.GetElementInstances(rawValue))
            {
                index++;
                var stepPath = new List<ContentCheckLocationStep>(path)
                {
                    new() { PropertyAlias = alias, ElementKey = instance.Key, Index = index },
                };

                var elementType = await GetContentTypeAsync(instance.ContentTypeKey, cache);
                if (elementType is not null)
                {
                    var matchingPolicies = await GetMatchingPoliciesAsync(
                        elementType.Key, elementType.CompositionKeys(), rootContent, cache, cancellationToken);
                    var matches = BuildPolicyMatches(matchingPolicies, elementType.Key, cascading: true);
                    if (matches.Count > 0)
                    {
                        results.Add(new ContentCheckResolvedTarget
                        {
                            Snapshot = new ContentCheckElementInstanceSnapshot(instance, rootContent.VersionId, elementType, defaultCulture, isTrial),
                            PolicyMatches = matches,
                            Path = stepPath,
                        });
                    }
                }

                var nestedProperties = NarrowNestedValues(instance, elementType, culture, segment, defaultCulture);
                await CascadeAsync(nestedProperties, rootContent, culture, segment, defaultCulture, results, cache, isTrial, cancellationToken, stepPath);
            }
        }
    }

    /// <summary>
    /// Picks, per property alias, the one nested value for the requested culture/segment, narrowing
    /// the culture and segment by the property's variance (null when it is invariant) like the
    /// snapshots do (see <see cref="ContentCheckElementInstanceSnapshot.SelectValue"/>).
    /// </summary>
    /// <param name="instance">The nested element instance whose values are narrowed.</param>
    /// <param name="elementType">The instance's element type, or null when it couldn't be loaded.</param>
    /// <param name="culture">The requested culture, or null.</param>
    /// <param name="segment">The requested segment, or null.</param>
    /// <param name="defaultCulture">The default language's ISO code, or null when unknown.</param>
    /// <returns>One entry per property alias that has a value for the requested culture/segment.</returns>
    internal static List<(string Alias, string? PropertyEditorAlias, object? RawValue)> NarrowNestedValues(
        ContentCheckElementInstance instance,
        IContentTypeComposition? elementType,
        string? culture,
        string? segment,
        string? defaultCulture = null)
    {
        var propertyTypes = ContentCheckElementInstanceSnapshot.IndexPropertyTypes(elementType);
        var result = new List<(string Alias, string? PropertyEditorAlias, object? RawValue)>();
        foreach (var group in instance.Values.GroupBy(v => v.Alias, StringComparer.OrdinalIgnoreCase))
        {
            propertyTypes.TryGetValue(group.Key, out var propertyType);
            var match = ContentCheckElementInstanceSnapshot.SelectValue(group, propertyType, culture, segment, defaultCulture);

            if (match is not null)
            {
                result.Add((match.Alias, match.PropertyEditorAlias, match.Value));
            }
        }

        return result;
    }

    private async Task<IContentType?> GetContentTypeAsync(Guid contentTypeKey, ResolutionCache cache)
    {
        if (cache.ContentTypes.TryGetValue(contentTypeKey, out var cached))
        {
            return cached;
        }

        var contentType = await _contentTypeService.GetAsync(contentTypeKey);
        cache.ContentTypes[contentTypeKey] = contentType;
        return contentType;
    }

    private async Task<IReadOnlyList<ContentCheckPolicy>> GetMatchingPoliciesAsync(
        Guid contentTypeKey, IEnumerable<Guid> compositionKeys, IContent rootContent, ResolutionCache cache, CancellationToken cancellationToken)
    {
        if (!cache.PoliciesByContentTypeKey.TryGetValue(contentTypeKey, out var policies))
        {
            var candidateKeys = new HashSet<Guid>(compositionKeys) { contentTypeKey };
            policies = await _policyService.GetPoliciesByContentTypeKeysAsync(candidateKeys, cancellationToken);
            cache.PoliciesByContentTypeKey[contentTypeKey] = policies;
        }

        return policies.Where(p => IsWithinStartNode(rootContent, p.StartNodeKey, cache)).ToList();
    }

    private bool IsWithinStartNode(IContent content, Guid? startNodeKey, ResolutionCache cache)
    {
        if (startNodeKey is null)
        {
            return true;
        }

        if (!cache.StartNodeIds.TryGetValue(startNodeKey.Value, out var startNodeId))
        {
            startNodeId = _entityService.Get(startNodeKey.Value)?.Id;
            cache.StartNodeIds[startNodeKey.Value] = startNodeId;
        }

        if (startNodeId is null)
        {
            return false;
        }

        return content.Path.Split(',').Contains(startNodeId.Value.ToString());
    }

    /// <summary>
    /// Groups each matching policy with its own provenance and resolved checks, dropping any
    /// policy that has no checks resolving to a registered check type. Cascading matches are always
    /// labeled <see cref="ContentCheckEffectiveCheckProvenance.Cascading"/> regardless of whether
    /// the policy targets the element type directly or via its own composition — once nested,
    /// that inner distinction doesn't matter to the outer view (mirrors
    /// <see cref="ContentCheckEffectiveChecksService"/>'s identical choice for the same reason).
    /// </summary>
    private List<ContentCheckResolvedPolicyMatch> BuildPolicyMatches(
        IEnumerable<ContentCheckPolicy> policies,
        Guid contentTypeKey,
        bool cascading)
    {
        var matches = new List<ContentCheckResolvedPolicyMatch>();
        foreach (var policy in policies)
        {
            var checks = ResolveChecks(policy);

            if (cascading)
            {
                // Markup checks are whole-page-only -- a
                // nested element instance has no URL of its own, so a markup check never survives
                // into a cascading match. It still resolves normally at the root (cascading: false).
                checks = checks.Where(r => r.CheckType is not IMarkupContentCheck).ToList();
            }

            if (checks.Count == 0)
            {
                continue;
            }

            var provenance = cascading
                ? ContentCheckEffectiveCheckProvenance.Cascading
                : policy.ContentTypeKey == contentTypeKey
                    ? ContentCheckEffectiveCheckProvenance.Direct
                    : ContentCheckEffectiveCheckProvenance.Composition;

            matches.Add(new ContentCheckResolvedPolicyMatch
            {
                Policy = policy,
                Provenance = provenance,
                Checks = checks,
            });
        }

        return matches;
    }

    private List<ResolvedContentCheck> ResolveChecks(ContentCheckPolicy policy)
    {
        var checks = new List<ResolvedContentCheck>();
        foreach (var check in policy.Checks)
        {
            var checkType = _checks.GetByAlias(check.CheckTypeAlias);
            if (checkType is null)
            {
                continue;
            }

            checks.Add(new ResolvedContentCheck
            {
                CheckKey = check.Key,
                CheckType = checkType,
                Name = check.Name,
                Config = check.Config,
                RequirementLevel = check.RequirementLevel,
                NotEvaluatedPolicy = check.NotEvaluatedPolicy,
            });
        }

        return checks;
    }

    /// <summary>
    /// Per-<see cref="ResolveAsync"/>-call memoization, so a page with many instances of the same
    /// element type (or a policy revisiting the same content type via several nested paths) pays
    /// for each content-type/policy/start-node lookup once, not once per instance.
    /// </summary>
    private sealed class ResolutionCache
    {
        public Dictionary<Guid, IContentType?> ContentTypes { get; } = [];

        public Dictionary<Guid, IReadOnlyList<ContentCheckPolicy>> PoliciesByContentTypeKey { get; } = [];

        public Dictionary<Guid, int?> StartNodeIds { get; } = [];
    }
}
