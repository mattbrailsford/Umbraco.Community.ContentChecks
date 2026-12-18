using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using static Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText.PlaceholderTextTestSupport;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText;

// S11: Leftover placeholder text
public class PlaceholderTextCheckTests
{
    public class HappyPath
    {
        // AC1. Given a Textarea holding "Lorem ipsum dolor sit amet"
        [TestFixture]
        public class GivenLoremIpsum
        {
            // When Leftover placeholder text runs
            [Test]
            public async Task NoPlaceholderFail()
            {
                var result = await Run(Page("intro", TextArea, "Lorem ipsum dolor sit amet"));

                var criterion = Criterion(result, "no-placeholder");
                Assert.Multiple(() =>
                {
                    Assert.That(criterion.Status, Is.EqualTo(ContentCheckStatus.Fail));
                    Assert.That(criterion.Targets.Single().PropertyAlias, Is.EqualTo("intro"));
                });
            }
        }

        // AC2. Given a Text String holding "Indsæt tekst" on a `da-DK` item
        [TestFixture]
        public class GivenDanishPhrase
        {
            // When Leftover placeholder text runs
            [Test]
            public async Task NoPlaceholderFail()
            {
                var result = await Run(Page("title", TextBox, "Indsæt tekst"), culture: "da-DK");

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC3. Given Rich Text holding "[insert quote here]"
        [TestFixture]
        public class GivenBracketMarker
        {
            // When Leftover placeholder text runs
            [Test]
            public async Task NoPlaceholderFail()
            {
                var result = await Run(Page("body", RichText, "<p>[insert quote here]</p>"));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }
    }

    public class SadPath
    {
        // AC4. Given a Text String holding "TODOS list"
        [TestFixture]
        public class GivenWholeWordsOnly
        {
            // When Leftover placeholder text runs
            [Test]
            public async Task NoPlaceholderPasses()
            {
                var result = await Run(Page("title", TextBox, "TODOS list"));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC5. Given an item with no placeholder phrases
        [TestFixture]
        public class GivenCleanContent
        {
            // When Leftover placeholder text runs
            [Test]
            public async Task NoPlaceholderPasses()
            {
                var result = await Run(Page("title", TextBox, "Welcome to our shop"));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // Markup is not text: a phrase inside a tag name or attribute is not placeholder text.
        [TestFixture]
        public class GivenPhraseOnlyInMarkup
        {
            [Test]
            public async Task NoPlaceholderPasses()
            {
                var result = await Run(Page("body", RichText, "<p class=\"todo\">Hello</p>"));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // A phrase with a space still matches when the editor's text breaks it up.
        [TestFixture]
        public class GivenPhraseBrokenUpByFormatting
        {
            [TestCase("<p>Lorem <strong>ipsum</strong> dolor</p>", TestName = "InlineTagBetweenWords")]
            [TestCase("<p>Lorem&nbsp;ipsum dolor</p>", TestName = "NonBreakingSpace")]
            [TestCase("<p>Lorem</p><p>ipsum</p>", TestName = "BlockBreak")]
            [TestCase("<p><b>TO</b>DO</p>", TestName = "TagInsideWord")]
            public async Task NoPlaceholderFail(string markup)
            {
                var result = await Run(Page("body", RichText, markup));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            [Test]
            public async Task NewlineInTextareaFails()
            {
                var result = await Run(Page("intro", TextArea, "Lorem\nipsum"));

                Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }
    }
}
