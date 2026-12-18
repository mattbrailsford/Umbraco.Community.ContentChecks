using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Shared shape of the Links criteria: each finds the links that have its problem. By default the
/// links judged are the anchors that have an <c>href</c>.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class LinkCriterionBase<TConfig> : ContentCheckListCriterionBase<LinkItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    protected sealed override string Noun => "link(s)";

    /// <inheritdoc />
    protected sealed override string NothingToJudge => "The page has no links.";

    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> Judged(IReadOnlyList<LinkItem> items)
        => items.Where(i => i.HasHref).ToList();

    /// <inheritdoc />
    protected sealed override ContentCheckTarget ToTarget(LinkItem item)
        => new() { Element = item.Element.ToTargetElement() };
}
