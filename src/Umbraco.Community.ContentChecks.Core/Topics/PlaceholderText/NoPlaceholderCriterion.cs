using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;

/// <summary>
/// Finds dummy text left in a field, such as "lorem ipsum" or "TODO".
/// </summary>
[ContentCheckCriterion(
    "placeholder-text",
    "no-placeholder",
    "No placeholder text",
    Description = "No text, textarea or rich text field still holds dummy text such as \"lorem ipsum\" or \"TODO\".",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Fail)]
internal sealed class NoPlaceholderCriterion : ContentCheckCriterionBase<TextItem, object>
{
    private const string ListName = "placeholderText";

    /// <inheritdoc />
    public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<TextItem> items,
        object config,
        ContentCheckCriterionContext context)
    {
        var judged = items.Where(i => !string.IsNullOrWhiteSpace(i.Text)).ToList();
        if (judged.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, "There is no text to judge.")];
        }

        var phrases = context.PhraseLists.Get(ListName, context.Culture);
        if (phrases.Count == 0)
        {
            return [Result(ContentCheckStatus.NotApplicable, "There are no placeholder phrases to look for in this language.")];
        }

        var matcher = BuildMatcher(phrases);
        var found = judged.Where(i => matcher.IsMatch(i.Text)).ToList();
        if (found.Count == 0)
        {
            return [Result(ContentCheckStatus.Pass, $"None of the {judged.Count} text field(s) holds placeholder text.")];
        }

        var instruction = found.Count == 1
            ? "Replace the placeholder text in this field with the real text"
            : $"Replace the placeholder text in these {found.Count} fields with the real text";
        return
        [
            Result(
                DefaultStatus,
                $"{found.Count} of {judged.Count} text field(s) hold placeholder text.",
                instruction,
                found.Select(i => i.ToTarget(ContentCheckQuote.ForMatch(i.Text, matcher.Match(i.Text).Index))).ToList()),
        ];
    }

    // A phrase matches as a whole word, so "TODO" is not found in "TODOS", and the space in a phrase
    // matches any run of whitespace (a line break, a non-breaking space). A phrase that starts
    // with a bracket, such as "[insert", is matched as typed, since it is only the start of a marker.
    private static Regex BuildMatcher(IReadOnlySet<string> phrases)
    {
        var parts = phrases
            .Where(p => p.Length > 0)
            .Select(p => Regex.Escape(p).Replace(@"\ ", @"\s+"))
            .Select(escaped => escaped.StartsWith(@"\[")
                ? escaped
                : $@"(?<![\p{{L}}\p{{N}}_]){escaped}(?![\p{{L}}\p{{N}}_])");
        return new Regex(
            string.Join('|', parts),
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));
    }
}
