using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;

/// <summary>
/// Finds dummy text such as "lorem ipsum" left in the content's text fields.
/// </summary>
/// <remarks>
/// Reads the Text String, Textarea and Rich Text properties, in blocks at any depth; Rich Text is
/// judged as the text a visitor reads, without its markup.
/// </remarks>
[ContentCheck("placeholder-text", "Placeholder text", Cost = ContentCheckCost.Free, Kind = ContentCheckKind.Deterministic)]
internal sealed partial class PlaceholderTextCheck : PropertyTopicContentCheckBase<TextItem, PlaceholderTextCheckConfig>
{
    private readonly ContentCheckFieldReader _fieldReader;
    private readonly IContentTypeService _contentTypeService;
    private readonly ILanguageService _languageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="PlaceholderTextCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">Shared check infrastructure.</param>
    /// <param name="criteria">The criteria collection.</param>
    /// <param name="phraseLists">The phrase lists criteria match against.</param>
    /// <param name="fieldReader">Reads the item's field values, and those of its blocks.</param>
    /// <param name="contentTypeService">Loads the element types of nested blocks.</param>
    /// <param name="languageService">Finds the default language.</param>
    /// <param name="logger">The logger.</param>
    public PlaceholderTextCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        IContentCheckPhraseLists phraseLists,
        ContentCheckFieldReader fieldReader,
        IContentTypeService contentTypeService,
        ILanguageService languageService,
        ILogger<PlaceholderTextCheck> logger)
        : base(infrastructure, criteria, phraseLists, logger)
    {
        _fieldReader = fieldReader;
        _contentTypeService = contentTypeService;
        _languageService = languageService;
    }

    /// <inheritdoc />
    public override string Description => "Checks that no dummy text such as \"lorem ipsum\" or \"TODO\" is left in the content.";

    /// <inheritdoc />
    protected override async Task<IReadOnlyList<TextItem>> CollectItemsAsync(
        ContentCheckContext context,
        PlaceholderTextCheckConfig config,
        CancellationToken cancellationToken)
    {
        var defaultCulture = context.Culture is null ? await _languageService.GetDefaultIsoCodeAsync() : null;
        var fields = _fieldReader.Read(
            context.Content,
            context.Culture,
            context.Segment,
            includeNestedBlocks: true,
            defaultCulture,
            ContentCheckElementTypeLookup.Create(_contentTypeService));

        var items = new List<TextItem>();
        foreach (var field in fields)
        {
            var text = ReadText(field);
            if (!string.IsNullOrWhiteSpace(text))
            {
                items.Add(new TextItem(field, text, context.Culture, context.Segment));
            }
        }

        return items;
    }

    private static string? ReadText(ContentCheckFieldValue field)
    {
        switch (field.PropertyEditorAlias)
        {
            case Constants.PropertyEditors.Aliases.TextBox:
            case Constants.PropertyEditors.Aliases.TextArea:
                return field.Value as string;
            case Constants.PropertyEditors.Aliases.RichText:
                var markup = field.Value is null ? null : ContentCheckLinkValueParser.ReadMarkup(field.Value);
                return markup is null ? null : WebUtility.HtmlDecode(Tags().Replace(InlineTags().Replace(markup, string.Empty), " "));
            default:
                return null;
        }
    }

    // Inline tags add no break, so "<b>TO</b>DO" reads as "TODO"; any other tag separates words.
    [GeneratedRegex(@"</?(?:a|abbr|b|code|em|i|mark|s|small|span|strong|sub|sup|u)(?:\s[^>]*)?>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InlineTags();

    [GeneratedRegex("<[^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex Tags();
}
