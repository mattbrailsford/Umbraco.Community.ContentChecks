using HtmlAgilityPack;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Markup;

// S4: Markup problems are sorted between editor and template
public class ContentCheckPageModelAttributionTests
{
    private static ContentCheckPageModel Build(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return ContentCheckPageModel.Build(document);
    }

    private static bool AnyInContentArea(ContentCheckPageModel model)
        => model.Links.Concat(model.Headings).Concat(model.Images).Any(e => e.InContentArea);

    public class HappyPath
    {
        // AC1. Given a page with a `<main>` element
        [TestFixture]
        public class GivenContentAreaFromMain
        {
            // When the page model is built
            [Test]
            public void ContentAreaMain()
            {
                var model = Build("<div role=\"main\"></div><main id=\"m\"></main><main></main>");

                Assert.That(model.ContentArea?.Id, Is.EqualTo("m"));
            }
        }

        // AC2. Given a page with no `<main>` and one `[role="main"]` element
        [TestFixture]
        public class GivenContentAreaFromRole
        {
            // When the page model is built
            [Test]
            public void ContentAreaElement()
            {
                var model = Build("<div id=\"other\"></div><div id=\"r\" role=\"main\"></div>");

                Assert.That(model.ContentArea?.Id, Is.EqualTo("r"));
            }
        }

        // AC3. Given a `<nav>` inside `<main>`
        [TestFixture]
        public class GivenExclusionsInsideMain
        {
            // When the page model is built
            [Test]
            public void LinksNavOutsideContentArea()
            {
                var model = Build("<main><a href=\"/in\">in</a><nav><a href=\"/nav\">nav</a></nav></main>");

                Assert.That(
                    model.Links.Where(l => !l.InContentArea).Select(l => l.Node.GetAttributeValue("href", string.Empty)),
                    Is.EqualTo(new[] { "/nav" }));
            }
        }
    }

    public class Locators
    {
        // Given an image whose src has an encoded ampersand
        [TestFixture]
        public class GivenEncodedSrc
        {
            // When the page model is built
            [Test]
            public void LocatorUsesDecodedValue()
            {
                var model = Build("<main><img src=\"/a.jpg?w=1&amp;h=2\"></main>");

                Assert.That(model.Images[0].Locator, Is.EqualTo("img[src=\"/a.jpg?w=1&h=2\"]"));
            }
        }
    }

    public class ContentAreaEdges
    {
        // Given a page with neither `<main>` nor `[role="main"]`
        [TestFixture]
        public class GivenNoContentArea
        {
            // When the page model is built
            [Test]
            public void ContentAreaIsNull() => Assert.That(Build("<div><a href=\"/x\">x</a></div>").ContentArea, Is.Null);

            // When the page model is built
            [Test]
            public void NoElementInContentArea() => Assert.That(AnyInContentArea(Build("<div><a href=\"/x\">x</a><h1>t</h1><img src=\"/i.jpg\"></div>")), Is.False);
        }

        // Given a `<header>` inside `<main>`
        [TestFixture]
        public class GivenHeaderInsideMain
        {
            // When the page model is built
            [Test]
            public void HeaderLinkOutsideContentArea() => Assert.That(Build("<main><header><a href=\"/h\">h</a></header></main>").Links[0].InContentArea, Is.False);
        }

        // Given a `<footer>` inside `<main>`
        [TestFixture]
        public class GivenFooterInsideMain
        {
            // When the page model is built
            [Test]
            public void FooterLinkOutsideContentArea() => Assert.That(Build("<main><footer><a href=\"/f\">f</a></footer></main>").Links[0].InContentArea, Is.False);
        }

        // Given a nested `[data-contentchecks-ignore]` inside `<main>`
        [TestFixture]
        public class GivenIgnoreInsideMain
        {
            // When the page model is built
            [Test]
            public void IgnoredLinkOutsideContentArea() => Assert.That(Build("<main><div data-contentchecks-ignore><p><a href=\"/i\">i</a></p></div></main>").Links[0].InContentArea, Is.False);
        }
    }
}
