using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds link text that says nothing on its own, such as "click here", or that is just a web address.
/// </summary>
[ContentCheckCriterion(
    "links",
    "not-generic",
    "Not generic",
    Description = "Link text says where the link goes, not just \"click here\" or a web address.",
    Group = "linkText",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed partial class NotGenericCriterion : LinkCriterionBase<object>
{
    private const string ListName = "genericLinkText";

    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
    {
        var generic = context.PhraseLists.Get(ListName, context.Culture);
        return judged.Where(i => i.Text.Length > 0 && (generic.Contains(i.Text.Trim('.', '!', ' ')) || BareUrl().IsMatch(i.Text))).ToList();
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "link text is generic or a bare web address.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Say where this link goes instead of using generic text or a web address"
            : $"Say where these {count} links go instead of using generic text or web addresses";

    [GeneratedRegex(@"^(https?://|www\.)\S+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareUrl();
}
