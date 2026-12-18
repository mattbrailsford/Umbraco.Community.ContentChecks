using HtmlAgilityPack;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Markup;

// Absolute and protocol-relative addresses on the site's own hosts match the fields they came from
public class ContentCheckOwnHostTests
{
    private static ContentCheckOwnHostNormalizer Own(string? pageUrl = "https://mysite.com/page/", params string[] domains)
        => ContentCheckOwnHostNormalizer.Create(domains, pageUrl);

    // When an address is on an own host
    [TestCase("https://mysite.com/media/x.jpg", "/media/x.jpg")]
    [TestCase("http://mysite.com/media/x.jpg?w=1", "/media/x.jpg?w=1")]
    [TestCase("//mysite.com/media/x.jpg", "/media/x.jpg")]
    [TestCase("https://MySite.COM/media/x.jpg", "/media/x.jpg")]
    [TestCase("https://mysite.com:443/media/x.jpg", "/media/x.jpg")]
    [TestCase("http://mysite.com:80/a", "/a")]
    [TestCase("https://mysite.com", "/")]
    [TestCase("https://mysite.com?a=1", "/?a=1")]
    [TestCase("https://mysite.com/a#top", "/a#top")]
    public void NormalizeMakesItPathAndQuery(string url, string expected)
        => Assert.That(Own().Normalize(url), Is.EqualTo(expected));

    // When an address is not on an own host, or is already relative
    [TestCase("https://other.com/media/x.jpg")]
    [TestCase("https://mysite.com.evil.com/media/x.jpg")]
    [TestCase("https://mysite.com:8443/media/x.jpg")]
    [TestCase("//cdn.mysite.com/x.jpg")]
    [TestCase("/media/x.jpg")]
    [TestCase("media/mysite.com/x.jpg")]
    [TestCase("mailto:me@mysite.com")]
    [TestCase("#top")]
    public void NormalizeLeavesItAlone(string url)
        => Assert.That(Own().Normalize(url), Is.EqualTo(url));

    // When the hosts come from the domains assigned to the root
    [Test]
    public void AssignedDomainsCountWhateverTheirShape()
    {
        var own = Own(null, "shop.example.dk/da", "https://www.example.dk", "example.dk:8080");

        Assert.Multiple(() =>
        {
            Assert.That(own.Normalize("https://shop.example.dk/a"), Is.EqualTo("/a"));
            Assert.That(own.Normalize("https://www.example.dk/b"), Is.EqualTo("/b"));
            Assert.That(own.Normalize("http://example.dk:8080/c"), Is.EqualTo("/c"));
            Assert.That(own.Normalize("https://example.dk/d"), Is.EqualTo("https://example.dk/d"));
        });
    }

    // When there are no own hosts
    [Test]
    public void NoHostsChangesNothing()
        => Assert.That(Own(null).Normalize("https://mysite.com/a"), Is.EqualTo("https://mysite.com/a"));

    // When the page has an absolute src and href on its own host, and on another host
    [Test]
    public void AbsoluteOwnHostAddressesAreAttributedToTheirFields()
    {
        var model = Model("""
            <main>
              <img src="https://mysite.com/media/own.jpg">
              <img src="//mysite.com/media/proto.jpg">
              <img src="https://cdn.other.com/media/other.jpg">
              <a href="https://MYSITE.com/pricing/">own</a>
              <a href="https://other.com/pricing/">other</a>
            </main>
            """);
        var index = ContentCheckAttributionIndex.Build(
            [
                MediaPicker("own", Guid.Parse("11111111-1111-1111-1111-111111111111")),
                MediaPicker("proto", Guid.Parse("22222222-2222-2222-2222-222222222222")),
                MediaPicker("other", Guid.Parse("33333333-3333-3333-3333-333333333333")),
                ExternalLink("pricing", "https://mysite.com/pricing/"),
            ],
            null,
            key => key.ToString()[0] switch { '1' => "/media/own.jpg", '2' => "/media/proto.jpg", _ => "https://cdn.other.com/media/other.jpg" },
            _ => null,
            Own());

        var attribution = ContentCheckPageAttribution.Build(model, index, null, null, Own());

        Assert.Multiple(() =>
        {
            Assert.That(Targets(attribution, model.Images[0]), Is.EqualTo(new[] { "own" }));
            Assert.That(Targets(attribution, model.Images[1]), Is.EqualTo(new[] { "proto" }));
            Assert.That(Targets(attribution, model.Images[2]), Is.EqualTo(new[] { "other" }));
            Assert.That(Targets(attribution, model.Links[0]), Is.EqualTo(new[] { "pricing" }));
            Assert.That(attribution.Get(model.Links[1]).Origin, Is.EqualTo(ContentCheckAttributionOrigin.OtherPage));
        });
    }

    // When the builder gets the fetched page's URL and the root has a domain
    [Test]
    public async Task BuilderUsesThePageUrlAndTheRootsDomains()
    {
        var pageKey = Guid.NewGuid();
        var rootKey = Guid.NewGuid();
        var domains = new Mock<IDomainService>();
        domains.Setup(d => d.GetAssignedDomainsAsync(It.IsAny<Guid>(), It.IsAny<bool>())).ReturnsAsync([]);
        domains.Setup(d => d.GetAssignedDomainsAsync(rootKey, false))
            .ReturnsAsync([Mock.Of<IDomain>(d => d.DomainName == "domain.example")]);
        IEnumerable<Guid> ancestors = [rootKey];
        var navigation = new Mock<IDocumentNavigationQueryService>();
        navigation.Setup(n => n.TryGetAncestorsKeys(pageKey, out ancestors)).Returns(true);
        var builder = new ContentCheckAttributionBuilder(
            new ContentCheckFieldReader(new ContentCheckElementSourceCollection(() => []), Mock.Of<IContentTypeService>(), Mock.Of<ILanguageService>()),
            Mock.Of<IPublishedUrlProvider>(),
            Mock.Of<IUmbracoContextFactory>(),
            domains.Object,
            navigation.Object,
            NullLogger<ContentCheckAttributionBuilder>.Instance);
        var content = new InMemoryContentCheckSnapshot(pageKey, "page")
            .SetValue("link", "[{\"type\":\"external\",\"url\":\"https://fetched.example/a/\"},{\"type\":\"external\",\"url\":\"https://domain.example/b/\"}]")
            .SetPropertyEditorAlias("link", "Umbraco.MultiUrlPicker");
        var model = Model("""<main><a href="/a/">a</a><a href="https://domain.example/b/">b</a></main>""");

        var attribution = await builder.BuildAsync(content, null, null, model, "https://fetched.example/page/", CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(Targets(attribution, model.Links[0]), Is.EqualTo(new[] { "link" }));
            Assert.That(Targets(attribution, model.Links[1]), Is.EqualTo(new[] { "link" }));
        });
    }

    private static string[] Targets(ContentCheckPageAttribution attribution, ContentCheckPageElement element)
        => attribution.Get(element).Targets.Select(t => t.PropertyAlias!).ToArray();

    private static ContentCheckPageModel Model(string html)
    {
        var document = new HtmlDocument();
        document.LoadHtml(html);
        return ContentCheckPageModel.Build(document);
    }

    private static ContentCheckFieldValue MediaPicker(string alias, Guid media)
        => new() { Alias = alias, PropertyEditorAlias = "Umbraco.MediaPicker3", Value = $"[{{\"mediaKey\":\"{media}\"}}]", Path = [] };

    private static ContentCheckFieldValue ExternalLink(string alias, string url)
        => new() { Alias = alias, PropertyEditorAlias = "Umbraco.MultiUrlPicker", Value = $"[{{\"type\":\"external\",\"url\":\"{url}\"}}]", Path = [] };
}
