using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

/// <summary>
/// Finds a canonical link that points at a different page than this one.
/// </summary>
/// <remarks>
/// Compares host, path and query. The scheme, a trailing slash, the case of the host and a
/// fragment are ignored.
/// </remarks>
[ContentCheckCriterion(
    "search-appearance",
    "canonical-points-here",
    "Canonical points here",
    Description = "The canonical link, if there is one, points at this page.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class CanonicalPointsHereCriterion : SearchAppearanceCriterionBase<object>
{
    /// <inheritdoc />
    protected override ContentCheckCriterionResult Judge(PageHeadItem item, object config, ContentCheckCriterionContext context)
    {
        if (item.CanonicalElement is null)
        {
            return Result(ContentCheckStatus.NotApplicable, "The page has no canonical link.");
        }

        if (!Uri.TryCreate(item.PageUrl, UriKind.Absolute, out var own))
        {
            return Result(ContentCheckStatus.NotEvaluated, "The page's own address isn't known, so the canonical link can't be compared.");
        }

        var canonical = Uri.TryCreate(own, item.Canonical, out var resolved) ? resolved : null;
        return canonical is not null && Same(own, canonical)
            ? Result(ContentCheckStatus.Pass, "The canonical link points at this page.")
            : Problem(
                $"The canonical link points to {item.Canonical}, not this page.",
                "Point the canonical link at this page, or leave it out",
                item.CanonicalElement);
    }

    // Scheme and port are left out on purpose: behind a proxy or TLS offload the fetched URL's scheme and port aren't the public ones.
    private static bool Same(Uri a, Uri b)
        => string.Equals(a.Host, b.Host, StringComparison.OrdinalIgnoreCase)
            && a.AbsolutePath.TrimEnd('/') == b.AbsolutePath.TrimEnd('/')
            && a.Query == b.Query;
}
