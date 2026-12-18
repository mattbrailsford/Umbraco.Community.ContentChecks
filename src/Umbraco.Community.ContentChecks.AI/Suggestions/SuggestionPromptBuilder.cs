using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Constants = Umbraco.Cms.Core.Constants;

namespace Umbraco.Community.ContentChecks.AI.Suggestions;

/// <summary>
/// Builds the system and user messages that ask the model for one new field value.
/// </summary>
internal sealed partial class SuggestionPromptBuilder
{
    /// <summary>
    /// The most characters of other page text that go into a prompt.
    /// </summary>
    public const int MaxPageTextLength = 4000;

    /// <summary>
    /// The heading that starts the page text in the user message. Everything after it is page text.
    /// </summary>
    public const string PageTextHeading = "Other text on the page:";

    private const string SystemMessage =
        """
        You write a replacement value for one field of a web page, so that the field passes the content checks it fails.
        Reply with a JSON object: { "value": string, "declined": boolean, "reason": string }.

        Rules:
        - Fix every listed problem, in the order they are listed. Earlier ones matter more.
        - Keep to the limits given for the field, such as its character limit.
        - Never invent names, numbers, dates, prices or quotes. If the value needs a fact you were not given, set "declined" to true, leave "value" empty and say in "reason" what is missing.
        - Do not repeat any of the earlier values you are given. Write something different.
        - Write in the same language and tone as the current value and the rest of the page.
        - "value" holds only the new value, with no explanation or surrounding quotes.
        - For a rich text field, the value is HTML markup. Keep the existing links, images and blocks (elements such as <umb-rte-block>) as they are, and only change what the problems need.
        """;

    /// <summary>
    /// Builds the prompt for a request.
    /// </summary>
    /// <param name="request">What to write a value for.</param>
    /// <returns>The system and user messages.</returns>
    public SuggestionPrompt Build(ContentCheckSuggestionWriteRequest request)
    {
        var field = request.Field;
        var isRichText = string.Equals(field.EditorAlias, Constants.PropertyEditors.Aliases.RichText, StringComparison.OrdinalIgnoreCase);
        var current = isRichText ? ContentCheckRichTextValue.MarkupOf(field.Value) : field.Value;

        var user = new StringBuilder();
        user.AppendLine($"Page: {request.Page.PageName}");
        user.AppendLine($"Field: {request.Page.FieldName}");
        user.AppendLine($"Field type: {(isRichText ? "Rich text (HTML markup)" : "Plain text")}");
        user.AppendLine();
        user.AppendLine("Current value:");
        user.AppendLine(string.IsNullOrWhiteSpace(current) ? "(empty)" : current);
        user.AppendLine();
        user.AppendLine("Problems to fix, in order:");
        for (var i = 0; i < request.Problems.Count; i++)
        {
            var problem = request.Problems[i];
            user.AppendLine($"{i + 1}. [{problem.RequirementLevel}] {problem.Instruction}");
        }

        user.AppendLine();
        user.AppendLine("Limits:");
        user.AppendLine(field.MaxLength is { } max
            ? $"- At most {max} characters."
            : "- No character limit.");

        if (request.EarlierSuggestions.Count > 0)
        {
            user.AppendLine();
            user.AppendLine("Earlier values that were not wanted. Do not repeat them:");
            foreach (var earlier in request.EarlierSuggestions)
            {
                user.AppendLine($"- {earlier}");
            }
        }

        var pageText = PageText(request.Page.OtherFields);
        if (pageText.Length > 0)
        {
            user.AppendLine();
            user.AppendLine(PageTextHeading);
            user.Append(pageText);
        }

        return new SuggestionPrompt(SystemMessage, user.ToString().TrimEnd());
    }

    private static string PageText(IReadOnlyList<KeyValuePair<string, string>> otherFields)
    {
        var text = new StringBuilder();
        foreach (var (name, stored) in otherFields)
        {
            var line = $"- {name}: {PlainText(stored)}";
            var room = MaxPageTextLength - text.Length;
            if (room <= 0)
            {
                break;
            }

            // Each line is followed by a newline, so keep one character back for it.
            if (line.Length + 1 > room)
            {
                line = line[..(room - 1)];
            }

            text.Append(line).Append('\n');
        }

        return text.ToString();
    }

    // Other fields are stored values. Rich Text arrives as { markup, blocks } JSON: read its markup and drop the tags.
    // Any other field is plain text and is kept as it is, so a "<brand>" typed in a textbox survives.
    private static string PlainText(string stored)
    {
        var markup = ContentCheckRichTextValue.MarkupOf(stored) ?? string.Empty;
        var isRichText = markup != stored;
        var text = isRichText ? WebUtility.HtmlDecode(HtmlTag().Replace(markup, " ")) : stored;
        return Whitespace().Replace(text, " ").Trim();
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex HtmlTag();

    [GeneratedRegex("\\s+")]
    private static partial Regex Whitespace();
}
