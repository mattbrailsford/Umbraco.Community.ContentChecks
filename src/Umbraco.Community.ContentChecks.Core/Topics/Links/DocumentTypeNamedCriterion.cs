using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Topics.Links;

/// <summary>
/// Finds links to a PDF or Office file whose text doesn't say what kind of file it is.
/// </summary>
[ContentCheckCriterion(
    "links",
    "document-type-named",
    "Document type named",
    Description = "Links to PDF and Office files say what kind of file they open.",
    Fixer = ContentCheckFixer.Editor,
    DefaultStatus = ContentCheckStatus.Warn)]
internal sealed class DocumentTypeNamedCriterion : LinkCriterionBase<object>
{
    // The extension, and the other names people know the file type by.
    private static readonly Dictionary<string, string[]> _typeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = ["pdf"],
        [".docx"] = ["docx", "word"],
        [".xlsx"] = ["xlsx", "excel"],
        [".pptx"] = ["pptx", "powerpoint"],
    };

    /// <inheritdoc />
    protected override IReadOnlyList<LinkItem> FindProblems(
        IReadOnlyList<LinkItem> judged, object config, ContentCheckCriterionContext context)
        => judged.Where(i => _typeNames.TryGetValue(ExtensionOf(i.Href), out var names)
            && !names.Any(n => i.Text.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();

    /// <inheritdoc />
    protected override string Describe(object config) => "link to a document whose text doesn't name the file type.";

    /// <inheritdoc />
    protected override string Instruction(int count)
        => count == 1
            ? "Add the file type to this link's text, for example \"(PDF)\""
            : $"Add the file type to the text of these {count} links, for example \"(PDF)\"";

    private static string ExtensionOf(string href)
    {
        var cut = href.IndexOfAny(['?', '#']);
        return Path.GetExtension(cut >= 0 ? href[..cut] : href);
    }
}
