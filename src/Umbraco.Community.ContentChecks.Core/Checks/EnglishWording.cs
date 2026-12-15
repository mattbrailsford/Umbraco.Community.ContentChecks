namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// The small English rules the editor-facing sentences share: which article a name takes, a name's
/// plural, and a name's form in the middle of a sentence. Deliberately simple: the article follows the
/// first letter, not the first sound.
/// </summary>
internal static class EnglishWording
{
    private static readonly string[] _silentH = ["hour", "honest", "honor", "honour", "heir"];

    private static readonly string[] _youSound = ["unic", "unif", "unio", "unit", "univ", "use", "usu", "uti", "eu", "one"];

    /// <summary>
    /// "an" when the first word starts with a vowel sound, else "a": "an SEO", "a URL", "an hour", "a user".
    /// </summary>
    /// <param name="word">The word the article goes in front of.</param>
    /// <returns>The article.</returns>
    public static string Article(string word)
    {
        var first = word.TrimStart().Split(' ')[0];
        if (first.Length == 0)
        {
            return "a";
        }

        // An initialism is said letter by letter, so its first letter's name decides (F is "eff", U is "you").
        if (first.Length > 1 && first.All(char.IsUpper))
        {
            return "AEFHILMNORSX".Contains(first[0]) ? "an" : "a";
        }

        var lower = first.ToLowerInvariant();
        if (_silentH.Any(lower.StartsWith))
        {
            return "an";
        }

        if (_youSound.Any(lower.StartsWith))
        {
            return "a";
        }

        return "aeiou".Contains(lower[0]) ? "an" : "a";
    }

    /// <summary>
    /// The word with its article in front: "an icon", "a card". A plural name takes none: "meta keywords".
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>The article and the word, or the word alone when it is plural.</returns>
    public static string WithArticle(string word) => IsPlural(word) ? word : $"{Article(word)} {word}";

    /// <summary>
    /// Whether the last word looks plural: it ends in "s" but not in "ss", "us" or "is" (address, status,
    /// analysis). A guess from the spelling, like <see cref="Plural"/>.
    /// </summary>
    /// <param name="name">The name, one or more words.</param>
    /// <returns>True when the last word looks plural.</returns>
    public static bool IsPlural(string name)
    {
        var last = name.TrimEnd().Split(' ')[^1].ToLowerInvariant();
        return last.Length > 1 && last.EndsWith('s') && !last.EndsWith("ss") && !last.EndsWith("us") && !last.EndsWith("is");
    }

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
