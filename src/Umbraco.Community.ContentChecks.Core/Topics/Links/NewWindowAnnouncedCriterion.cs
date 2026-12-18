using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds links that open in a new window without saying so.
/// </summary>
[ContentCheckCriterion(
    "links",
    "new-window-announced",
    "New window announced",
    Description = "Links that open in a new window say so in their text, label or title.",
    Fixer = ContentCheckFixer.Both,
    DefaultStatus = ContentCheckStatus.Warn,
    DefaultOn = false)]
internal sealed partial class NewWindowAnnouncedCriterion : LinkCriterionBase<object>
{
    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
        => judged.Where(i => i.IsNewWindow
            && !Hint().IsMatch(i.VisibleText)
            && !Hint().IsMatch(i.AriaLabel)
            && !Hint().IsMatch(i.Title)).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "link opens in a new window without saying so.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Say in this link's text that it opens in a new window, or open it in the same window"
            : $"Say in the text of these {count} links that they open in a new window, or open them in the same window";

    [GeneratedRegex(@"new window|nyt vindue", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Hint();
}
