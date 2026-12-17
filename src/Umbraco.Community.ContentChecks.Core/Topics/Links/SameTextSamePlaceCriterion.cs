using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds links with the same text that go to different places, which leaves them indistinguishable.
/// </summary>
[ContentCheckCriterion(
    "links",
    "same-text-same-place",
    "Same text, same place",
    Description = "Links with the same text go to the same place.",
    Group = "linkText",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class SameTextSamePlaceCriterion : LinkCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
    {
        var clashing = judged
            .Where(i => i.Text.Length > 0)
            .GroupBy(i => i.Text, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(i => i.Href).Distinct(StringComparer.Ordinal).Count() > 1)
            .SelectMany(g => g)
            .ToHashSet();

        return judged.Where(clashing.Contains).ToList();
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "link text is shared with a link to a different place.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => $"Give each of these {count} links its own text, or send them to the same place";
}
