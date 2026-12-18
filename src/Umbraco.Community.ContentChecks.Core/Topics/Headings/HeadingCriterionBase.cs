using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Shared shape of the Headings criteria: each picks the headings it judges and finds those with its problem.
/// </summary>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class HeadingCriterionBase<TConfig> : ContentCheckListCriterionBase<HeadingItem, TConfig>
    where TConfig : class, new()
{
    /// <inheritdoc />
    protected sealed override string Noun => "heading(s)";

    /// <inheritdoc />
    protected override string NothingToJudge => "The page has no headings.";

    /// <inheritdoc />
    protected sealed override ContentCheckTarget ToTarget(HeadingItem item)
        => new() { Element = item.Element.ToTargetElement() };

    /// <inheritdoc />
    protected sealed override string Summary(int found, int judged, TConfig config)
        => $"{found} {Noun}: {Describe(config)}";
}
