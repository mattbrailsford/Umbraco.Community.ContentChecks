using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Images;

/// <summary>
/// Finds alt text that starts with a phrase like "image of", which a screen reader has already said.
/// </summary>
[ContentCheckCriterion(
    "images",
    "alt-no-prefix",
    "No \"image of\" prefix",
    Description = "Alt text doesn't start with \"image of\" or similar, as screen readers already say it is an image.",
    Group = "altTextQuality",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class AltNoPrefixCriterion : ImageCriterionBase<object>
{
    private const string ListName = "altTextPrefix";

    /// <inheritdoc />
    protected override IReadOnlyList<ImageItem> FindProblems(
        IReadOnlyList<ImageItem> items, object config, ContentCheckCriterionContext context)
    {
        var prefixes = context.PhraseLists.Get(ListName, context.Culture);
        return items.Where(i => i.Alt.Length > 0 && prefixes.Any(p => StartsWithPhrase(i.Alt, p))).ToList();
    }

    /// <inheritdoc />
    protected override string Describe(object config) => "alt text starts with a phrase like \"image of\".";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Start this image's description with what it shows, not \"image of\""
            : $"Start the descriptions of these {count} images with what they show, not \"image of\"";

    // The phrase must end a word, so "image of" doesn't match "image office".
    private static bool StartsWithPhrase(string alt, string phrase)
        => phrase.Length > 0
            && alt.StartsWith(phrase, StringComparison.OrdinalIgnoreCase)
            && (alt.Length == phrase.Length || !char.IsLetterOrDigit(alt[phrase.Length]));
}
