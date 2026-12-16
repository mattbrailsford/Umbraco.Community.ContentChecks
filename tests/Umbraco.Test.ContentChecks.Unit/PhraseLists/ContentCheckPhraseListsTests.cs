using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Tests.Unit.PhraseLists;

// S3: Phrase lists per language
public class ContentCheckPhraseListsTests
{
    private const string GenericLinkText = "genericLinkText";

    public class HappyPath
    {
        // AC1. Given no site files
        [TestFixture]
        public class GivenBuiltInEnglish
        {
            // When `genericLinkText` is asked for `en-US`
            [Test]
            public void ContainsClickHereReadMoreHereMoreLink()
            {
                using var site = new SiteFolder();

                var phrases = site.Create().Get(GenericLinkText, "en-US");

                Assert.That(phrases, Is.EquivalentTo(new[] { "click here", "read more", "here", "more", "link" }).IgnoreCase);
            }
        }

        // AC2. Given no site files
        [TestFixture]
        public class GivenBuiltInDanish
        {
            // When `genericLinkText` is asked for `da-DK`
            [Test]
            public void ContainsKlikHerLSMere()
            {
                using var site = new SiteFolder();

                var phrases = site.Create().Get(GenericLinkText, "da-DK");

                Assert.That(phrases, Does.Contain("klik her").And.Contain("læs mere"));
            }
        }

        // AC3. Given `config/content-checks/da.json` adding "se mere" to `genericLinkText`
        [TestFixture]
        public class GivenSiteFileAdds
        {
            // When `genericLinkText` is asked for `da-DK`
            [Test]
            public void ContainsSeMereLSMere()
            {
                using var site = new SiteFolder();
                site.Write("da.json", """{ "genericLinkText": { "add": [" se mere "] } }""");

                var phrases = site.Create().Get(GenericLinkText, "da-DK");

                Assert.That(phrases, Does.Contain("se mere").And.Contain("læs mere"));
            }
        }

        // AC4. Given a site `en.json` removing "more" from `genericLinkText`
        [TestFixture]
        public class GivenSiteFileRemoves
        {
            // When `genericLinkText` is asked for `en-GB`
            [Test]
            public void DoesNotContainMore()
            {
                using var site = new SiteFolder();
                site.Write("en.json", """{ "genericLinkText": { "remove": ["More"] } }""");

                var phrases = site.Create().Get(GenericLinkText, "en-GB");

                Assert.That(phrases, Does.Not.Contain("more"));
                Assert.That(phrases, Does.Contain("read more"));
            }
        }

        // AC5. Given a `nb-NO` language whose fallback language is `da-DK`, and no Norwegian lists
        [TestFixture]
        public class GivenUmbracoFallbackLanguage
        {
            // When `genericLinkText` is asked for `nb-NO`
            [Test]
            public void DanishListReturned()
            {
                using var site = new SiteFolder();
                site.Write("da-DK.json", """{ "genericLinkText": { "add": ["kun-da-dk"] } }""");
                var languages = new Mock<ILanguageService>();
                languages.Setup(l => l.GetAsync("nb-NO")).ReturnsAsync(Language("nb-NO", "da-DK"));
                languages.Setup(l => l.GetAsync("da-DK")).ReturnsAsync(Language("da-DK", null));

                var phrases = site.Create(languages.Object).Get(GenericLinkText, "nb-NO");

                Assert.That(phrases, Does.Contain("kun-da-dk"));
                Assert.That(phrases, Does.Not.Contain("click here"));
            }
        }

        // AC6. Given `ContentChecks:PhraseLists:Path` set to `App_Data/phrases`
        [TestFixture]
        public class GivenPathSetting
        {
            // When the site starts
            [Test]
            public void SiteFilesReadFromFolder()
            {
                using var site = new SiteFolder("App_Data/phrases");
                site.Write("da.json", """{ "genericLinkText": { "add": ["se mere"] } }""");

                var phrases = site.Create().Get(GenericLinkText, "da");

                Assert.That(phrases, Does.Contain("se mere"));
            }
        }
    }

    public class SadPath
    {
        // AC7. Given a `de-DE` content culture with no German list and no fallback language
        [TestFixture]
        public class GivenUnknownLanguage
        {
            // When `genericLinkText` is asked for `de-DE`
            [Test]
            public void EnglishListReturned()
            {
                using var site = new SiteFolder();

                var phrases = site.Create().Get(GenericLinkText, "de-DE");

                Assert.That(phrases, Does.Contain("click here"));
            }
        }

        // AC8. Given a site `da.json` that is not valid JSON
        [TestFixture]
        public class GivenMalformedSiteFile
        {
            // When the site starts
            [Test]
            public void WarningLoggedBuiltDanishListUsed()
            {
                using var site = new SiteFolder();
                site.Write("da.json", "{ not json");
                var logger = new CapturingLogger();

                var phrases = site.Create(logger: logger).Get(GenericLinkText, "da-DK");

                Assert.That(logger.Entries.Select(e => e.Level), Is.EqualTo(new[] { LogLevel.Warning }));
                Assert.That(phrases, Does.Contain("klik her"));
            }
        }
    }

    public class PhraseSets
    {
        // Given a list that has phrases
        [TestFixture]
        public class GivenAListWithPhrases
        {
            // When it is asked for
            [Test]
            public void ContainsMatchesAnyCasing()
            {
                using var site = new SiteFolder();

                var phrases = site.Create().Get(GenericLinkText, "en-US");

                Assert.That(phrases.Contains("CLICK HERE"), Is.True);
                Assert.That(phrases.Contains("Read More"), Is.True);
            }
        }

        // Given a list no culture has
        [TestFixture]
        public class GivenUnknownList
        {
            // When it is asked for
            [Test]
            public void EmptySetThatContainsNothing()
            {
                using var site = new SiteFolder();

                IReadOnlySet<string> phrases = site.Create().Get("noSuchList", "en-US");

                Assert.That(phrases, Is.Empty);
                Assert.That(phrases.Contains("click here"), Is.False);
            }
        }
    }

    private static ILanguage Language(string isoCode, string? fallback)
        => Mock.Of<ILanguage>(l => l.IsoCode == isoCode && l.FallbackIsoCode == fallback);

    private sealed class SiteFolder : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "phrase-lists-" + Guid.NewGuid().ToString("N"));
        private readonly string _relative;

        public SiteFolder(string relative = "config/content-checks")
        {
            _relative = relative;
            Directory.CreateDirectory(_root);
        }

        public void Write(string fileName, string json)
        {
            var folder = Path.Combine(_root, _relative);
            Directory.CreateDirectory(folder);
            System.IO.File.WriteAllText(Path.Combine(folder, fileName), json);
        }

        public ContentCheckPhraseLists Create(ILanguageService? languages = null, ILogger<ContentCheckPhraseLists>? logger = null)
        {
            var host = Mock.Of<IHostEnvironment>(h => h.ContentRootPath == _root);
            var options = Options.Create(new ContentCheckPhraseListOptions { Path = _relative });
            return new ContentCheckPhraseLists(options, host, languages ?? Mock.Of<ILanguageService>(), logger ?? new CapturingLogger());
        }

        public void Dispose() => Directory.Delete(_root, recursive: true);
    }

    private sealed class CapturingLogger : ILogger<ContentCheckPhraseLists>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }
}
