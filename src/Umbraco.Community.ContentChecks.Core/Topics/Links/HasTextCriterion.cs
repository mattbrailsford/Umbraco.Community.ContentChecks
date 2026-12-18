using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds links with nothing to say where they go: no text, no <c>aria-label</c>, no <c>title</c> and no image.
/// A link whose image the run's Images check already reports (<c>alt-present</c> or <c>linked-image-alt</c>, when on) is left to it, so it is not reported twice.
/// </summary>
[ContentCheckCriterion(
    "links",
    "has-text",
    "Has text",
    Description = "Every link has text, a label or an image with alt text that says where it goes.",
    Group = "linkText",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class HasTextCriterion : LinkCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
        => judged.Where(i => i.Text.Length == 0 && i.Title.Length == 0 && !i.HasImageReportedByImagesCheck).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "no text, label, title or described image.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Give this link text that says where it goes"
            : $"Give these {count} links text that says where they go";
}
