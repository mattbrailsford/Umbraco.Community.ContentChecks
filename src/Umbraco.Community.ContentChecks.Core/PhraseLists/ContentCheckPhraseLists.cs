using System.Collections.Frozen;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;

namespace Umbraco.Community.ContentChecks.Core.PhraseLists;

/// <summary>
/// Default <see cref="IContentCheckPhraseLists"/>: embedded lists plus site files, all read once
/// when the service is created.
/// </summary>
internal sealed class ContentCheckPhraseLists : IContentCheckPhraseLists
{
    private const string FallbackCulture = "en";
    private const string EmbeddedPrefix = ".Resources.";
    private const string FileSuffix = ".json";

    private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

    private static readonly IReadOnlySet<string> _empty = FrozenSet<string>.Empty;

    private readonly Dictionary<string, Dictionary<string, FrozenSet<string>>> _lists = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILanguageService _languageService;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckPhraseLists"/> class.
    /// Reads the embedded lists and the site files.
    /// </summary>
    /// <param name="options">Where the site files live.</param>
    /// <param name="hostEnvironment">Gives the content root the path is relative to.</param>
    /// <param name="languageService">Gives each language's fallback language.</param>
    /// <param name="logger">Where unreadable site files are reported.</param>
    public ContentCheckPhraseLists(
        IOptions<ContentCheckPhraseListOptions> options,
        IHostEnvironment hostEnvironment,
        ILanguageService languageService,
        ILogger<ContentCheckPhraseLists> logger)
    {
        _languageService = languageService;

        var embedded = ReadEmbedded();
        var site = ReadSiteFiles(Path.Combine(hostEnvironment.ContentRootPath, options.Value.Path), logger);

        foreach (var culture in embedded.Keys.Union(site.Keys, StringComparer.OrdinalIgnoreCase))
        {
            embedded.TryGetValue(culture, out var builtIn);
            site.TryGetValue(culture, out var own);
            _lists[culture] = Combine(builtIn, own);
        }
    }

    /// <inheritdoc />
    public IReadOnlySet<string> Get(string listName, string? culture)
    {
        foreach (var candidate in Candidates(culture))
        {
            if (_lists.TryGetValue(candidate, out var lists)
                && lists.TryGetValue(listName, out var phrases)
                && phrases.Count > 0)
            {
                return phrases;
            }
        }

        return _empty;
    }

    private static string LanguageOf(string culture)
    {
        var dash = culture.IndexOf('-');
        return dash < 0 ? culture : culture[..dash];
    }

    private static string Normalize(string phrase) => phrase.Trim();

    private static Dictionary<string, FrozenSet<string>> Combine(
        Dictionary<string, PhraseListFile>? builtIn,
        Dictionary<string, PhraseListFile>? site)
    {
        var result = new Dictionary<string, FrozenSet<string>>(StringComparer.OrdinalIgnoreCase);
        var names = (builtIn?.Keys ?? Enumerable.Empty<string>()).Union(site?.Keys ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);

        foreach (var name in names)
        {
            var phrases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var list in new[] { builtIn?.GetValueOrDefault(name), site?.GetValueOrDefault(name) })
            {
                if (list is null)
                {
                    continue;
                }

                foreach (var phrase in list.Add ?? [])
                {
                    phrases.Add(Normalize(phrase));
                }
            }

            foreach (var phrase in site?.GetValueOrDefault(name)?.Remove ?? [])
            {
                phrases.Remove(Normalize(phrase));
            }

            phrases.Remove(string.Empty);
            result[name] = phrases.ToFrozenSet(StringComparer.OrdinalIgnoreCase);
        }

        return result;
    }

    private static Dictionary<string, Dictionary<string, PhraseListFile>> ReadEmbedded()
    {
        var result = new Dictionary<string, Dictionary<string, PhraseListFile>>(StringComparer.OrdinalIgnoreCase);
        var assembly = typeof(ContentCheckPhraseLists).Assembly;

        foreach (var resource in assembly.GetManifestResourceNames())
        {
            var start = resource.IndexOf(EmbeddedPrefix, StringComparison.Ordinal);
            if (start < 0 || !resource.EndsWith(FileSuffix, StringComparison.Ordinal))
            {
                continue;
            }

            var culture = resource[(start + EmbeddedPrefix.Length)..^FileSuffix.Length];
            using var stream = assembly.GetManifestResourceStream(resource)!;
            result[culture] = JsonSerializer.Deserialize<Dictionary<string, PhraseListFile>>(stream, _jsonOptions) ?? [];
        }

        return result;
    }

    private static Dictionary<string, Dictionary<string, PhraseListFile>> ReadSiteFiles(string folder, ILogger logger)
    {
        var result = new Dictionary<string, Dictionary<string, PhraseListFile>>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder))
        {
            return result;
        }

        foreach (var file in Directory.EnumerateFiles(folder, "*" + FileSuffix))
        {
            try
            {
                using var stream = File.OpenRead(file);
                var lists = JsonSerializer.Deserialize<Dictionary<string, PhraseListFile>>(stream, _jsonOptions);
                result[Path.GetFileNameWithoutExtension(file)] = lists ?? [];
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Content check phrase list file {File} could not be read and is skipped; the built-in list is used.", file);
            }
        }

        return result;
    }

    // R14: the culture, its language, each language in the fallback chain (and its language), then English.
    private IEnumerable<string> Candidates(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            yield return FallbackCulture;
            yield break;
        }

        yield return culture;
        yield return LanguageOf(culture);

        // The CMS language service is async; criteria are not. Languages are cached by the CMS and
        // this is reached only when the culture and its language have no list.
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { culture };
        var current = _languageService.GetAsync(culture).GetAwaiter().GetResult();
        while (current?.FallbackIsoCode is { Length: > 0 } fallback && seen.Add(fallback))
        {
            yield return fallback;
            yield return LanguageOf(fallback);
            current = _languageService.GetAsync(fallback).GetAwaiter().GetResult();
        }

        yield return FallbackCulture;
    }

    private sealed class PhraseListFile
    {
        public string[]? Add { get; set; }

        public string[]? Remove { get; set; }
    }
}
