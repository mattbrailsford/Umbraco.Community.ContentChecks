namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// The small English rules the editor-facing sentences share: which article a name takes, a name's
/// plural, and a name's form in the middle of a sentence. Deliberately simple: the article follows the
/// first letter, not the first sound.
/// </summary>
internal static class EnglishWording
{
    /// <summary>
    /// "an" when the word starts with a vowel letter, else "a".
    /// </summary>
    /// <param name="word">The word the article goes in front of.</param>
    /// <returns>The article.</returns>
    public static string Article(string word)
        => word.Length > 0 && "aeiouAEIOU".Contains(word[0]) ? "an" : "a";

    /// <summary>
    /// The word with its article in front: "an icon", "a card".
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The article and the word.</returns>
    public static string WithArticle(string word) => $"{Article(word)} {word}";

    /// <summary>
    /// A name in the middle of a sentence: each word in lower case, except a word with a capital after
    /// its first letter (SEO, iPhone), which is kept as written.
    /// </summary>
    /// <param name="name">The name as editors see it, for example "Meta description".</param>
    /// <returns>The name for mid-sentence use.</returns>
    public static string MidSentence(string name)
    {
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word.Skip(1).Any(char.IsUpper) ? word : word.ToLowerInvariant());
        return string.Join(' ', words);
    }

    /// <summary>
    /// The plural of the last word, by the plain rules: s, x, z, ch and sh take "es", a consonant and
    /// "y" become "ies", anything else takes "s". Irregular words (person, child) are not handled.
    /// </summary>
    /// <param name="name">The singular name.</param>
    /// <returns>The plural name.</returns>
    public static string Plural(string name)
    {
        var lower = name.ToLowerInvariant();
        if (lower.EndsWith('s') || lower.EndsWith('x') || lower.EndsWith('z') || lower.EndsWith("ch") || lower.EndsWith("sh"))
        {
            return name + "es";
        }

        if (lower.Length > 1 && lower.EndsWith('y') && !"aeiou".Contains(lower[^2]))
        {
            return name[..^1] + "ies";
        }

        return name + "s";
    }
}
