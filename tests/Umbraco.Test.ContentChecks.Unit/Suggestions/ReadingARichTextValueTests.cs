using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// The one place a field is told to be Rich Text, and a stored value is read: by editor alias, and as JSON.
/// </summary>
public class ReadingARichTextValueTests
{
    [TestFixture]
    public class GivenTheRichTextEditorAlias
    {
        [Test]
        public void ItIsRichTextWhateverTheCase()
            => Assert.That(ContentCheckRichTextValue.IsRichText("umbraco.richtext"), Is.True);
    }

    [TestFixture]
    public class GivenATextboxAlias
    {
        [Test]
        public void ItIsNotRichText()
            => Assert.That(ContentCheckRichTextValue.IsRichText("Umbraco.TextBox"), Is.False);
    }

    [TestFixture]
    public class GivenNoEditorAlias
    {
        [Test]
        public void ItIsNotRichText()
            => Assert.That(ContentCheckRichTextValue.IsRichText(null), Is.False);
    }

    [TestFixture]
    public class GivenTextThatIsNotJson
    {
        [Test]
        public void NothingIsParsed()
            => Assert.That(ContentCheckRichTextValue.ParseJsonOrNull("<p>Hello</p>"), Is.Null);
    }

    [TestFixture]
    public class GivenAJsonObject
    {
        [Test]
        public void ItIsParsed()
            => Assert.That(ContentCheckRichTextValue.ParseJsonOrNull("{\"markup\":\"x\"}"), Is.Not.Null);
    }

    [TestFixture]
    public class GivenAStoredValueWithMarkupAndTags
    {
        [Test]
        public void ThePlainTextHasNoTagsOrExtraSpaces()
            => Assert.That(
                ContentCheckRichTextValue.PlainTextOf("{\"markup\":\"<p>Hello <strong>big</strong>\\n world &amp; all</p>\",\"blocks\":{}}"),
                Is.EqualTo("Hello big world & all"));
    }

    [TestFixture]
    public class GivenRawMarkup
    {
        [Test]
        public void ThePlainTextHasNoTags()
            => Assert.That(ContentCheckRichTextValue.PlainTextOf("<p>Hello</p>"), Is.EqualTo("Hello"));
    }
}
