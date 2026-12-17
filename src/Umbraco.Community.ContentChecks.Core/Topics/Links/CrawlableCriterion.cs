using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds links that lead nowhere a search engine or assistive technology can follow: <c>href="#"</c>,
/// <c>javascript:</c> addresses, or no <c>href</c> at all.
/// </summary>
[ContentCheckCriterion(
    "links",
    "crawlable",
    "Crawlable",
    Description = "Links have a real address that can be followed, not \"#\" or a script.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class CrawlableCriterion : LinkCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> Judged(IReadOnlyList<LinkItem> items) => items;

    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
        => judged.Where(i => !i.HasHref
            || i.Href == "#"
            || i.Href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase)).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "link has no real address to follow.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Give this link a real address"
            : $"Give these {count} links a real address";
}
