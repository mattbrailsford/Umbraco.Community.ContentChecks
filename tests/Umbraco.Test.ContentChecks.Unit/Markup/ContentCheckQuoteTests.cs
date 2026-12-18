using HtmlAgilityPack;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Markup;

// Quote line on issue rows
public class ContentCheckQuoteTests
{
    private static ContentCheckPageElement Element(string html, Func<ContentCheckPageModel, IReadOnlyList<ContentCheckPageElement>> pick)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return pick(ContentCheckPageModel.Build(document)).Single();
    }

    [Test]
    public void HeadingQuotesItsText()
        => Assert.That(Element("<main><h2>Our  <em>services</em></h2></main>", m => m.Headings).Quote, Is.EqualTo("“Our services”"));

    [Test]
    public void EmptyHeadingHasNoQuote()
        => Assert.That(Element("<main><h2>&nbsp;</h2></main>", m => m.Headings).Quote, Is.Null);

    [Test]
    public void BoldParagraphQuotesItsText()
        => Assert.That(Element("<main><p><strong>Contact</strong></p></main>", m => m.BoldParagraphs).Quote, Is.EqualTo("“Contact”"));

    [Test]
    public void LinkQuotesTextAndTarget()
        => Assert.That(Element("<main><a href=\"/pricing\">click here</a></main>", m => m.Links).Quote, Is.EqualTo("“click here” → /pricing"));

    [Test]
    public void LinkWithoutTextQuotesItsTargetOnly()
        => Assert.That(Element("<main><a href=\"/pricing\"></a></main>", m => m.Links).Quote, Is.EqualTo("→ /pricing"));

    [Test]
    public void LinkWithoutHrefQuotesItsText()
        => Assert.That(Element("<main><a>read on</a></main>", m => m.AnchorsWithoutHref).Quote, Is.EqualTo("“read on”"));

    [Test]
    public void ImageQuotesItsFileNameWithoutQueryString()
        => Assert.That(Element("<main><img src=\"/media/a1/team-photo.jpg?width=300\"></main>", m => m.Images).Quote, Is.EqualTo("team-photo.jpg"));

    [Test]
    public void ImageWithoutSrcFallsBackToAlt()
        => Assert.That(Element("<main><img alt=\"The team\"></main>", m => m.Images).Quote, Is.EqualTo("“The team”"));

    [Test]
    public void ImageWithNothingToNameItHasNoQuote()
        => Assert.That(Element("<main><img></main>", m => m.Images).Quote, Is.Null);

    [Test]
    public void LongHeadingIsCutWithAnEllipsis()
    {
        var quote = Element($"<main><h1>{new string('a', 200)}</h1></main>", m => m.Headings).Quote!;
        Assert.That(quote, Is.EqualTo($"“{new string('a', 79)}…”"));
    }

    [Test]
    public void MarkupInATextIsNeverKeptAsMarkup()
    {
        var quote = Element("<main><h1>&lt;b&gt;x&lt;/b&gt;</h1></main>", m => m.Headings).Quote!;
        Assert.That(quote, Is.EqualTo("“<b>x</b>”"));
    }

    [Test]
    public void TargetElementCarriesTheQuote()
        => Assert.That(Element("<main><h1>Hi</h1></main>", m => m.Headings).ToTargetElement().Quote, Is.EqualTo("“Hi”"));

    [Test]
    public void MatchQuotesFromTheWordsFoundOnwards()
        => Assert.That(ContentCheckQuote.ForMatch("Intro. Lorem ipsum dolor", 7), Is.EqualTo("“Lorem ipsum dolor”"));
}
