using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Headings;

/// <summary>
/// Finds a page with no <c>h1</c> (fail), or with several (warn, unless allowed). Looks at the whole page.
/// </summary>
[ContentCheckCriterion(
    "headings",
    "one-h1",
    "One main heading",
    Description = "The page has exactly one main heading (h1).",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class OneH1Criterion : ContentCheckCriterionBase<HeadingItem, OneH1Criterion.Settings>
{
    /// <inheritdoc />
    public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<HeadingItem> items, Settings config, ContentCheckCriterionContext context)
    {
        var h1s = items.Where(i => !i.IsFake && i.Level == 1).ToList();

        if (h1s.Count == 0)
        {
            return [Result(DefaultStatus, "The page has no main heading (h1).", "Give the page a main heading")];
        }

        if (h1s.Count > 1 && !config.AllowSeveral)
        {
            return
            [
                Result(
                    ContentCheckStatus.Warn,
                    $"{h1s.Count} main headings (h1) on the page.",
                    $"Keep one main heading and make the other {h1s.Count - 1} a lower level",
                    h1s.Select(i => new ContentCheckTarget { Element = i.Element.ToTargetElement() }).ToList()),
            ];
        }

        return [Result(ContentCheckStatus.Pass, "The page has one main heading.")];
    }

    private ContentCheckCriterionResult Result(
        ContentCheckStatus status,
        string message,
        string? instruction = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => new()
        {
            Alias = Alias,
            Name = Name,
            Status = status,
            Message = message,
            Instruction = instruction,
            Targets = targets ?? [],
        };

    /// <summary>
    /// The settings of <see cref="OneH1Criterion"/>.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>
        /// Gets or sets a value indicating whether more than one h1 is accepted.
        /// </summary>
        [ContentCheckField(Label = "Allow several", Description = "Accept more than one main heading (h1) on a page.")]
        public bool AllowSeveral { get; set; }
    }
}
