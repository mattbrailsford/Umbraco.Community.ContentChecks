using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Community.ContentChecks.Core.Topics.SearchAppearance;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.SearchAppearance;

public class PublishedContentSiteNameProviderTests
{
    private static readonly Guid _page = Guid.NewGuid();
    private static readonly Guid _parent = Guid.NewGuid();
    private static readonly Guid _root = Guid.NewGuid();

    [Test]
    public async Task RootAncestorIsPicked()
    {
        // Ancestors come nearest first, so the root is last.
        var provider = Create([_parent, _root], (_parent, Content("Section")), (_root, Content("Acme")));

        Assert.That(await provider.GetSiteNameAsync(_page, null), Is.EqualTo("Acme"));
    }

    [Test]
    public async Task RootPageNamesItself()
    {
        var provider = Create([], (_page, Content("Acme")));

        Assert.That(await provider.GetSiteNameAsync(_page, null), Is.EqualTo("Acme"));
    }

    [Test]
    public async Task CultureVariantNameIsUsed()
    {
        var provider = Create([_root], (_root, Content("Acme", ("da-DK", "Acme DK"))));

        Assert.That(await provider.GetSiteNameAsync(_page, "da-DK"), Is.EqualTo("Acme DK"));
    }

    [Test]
    public async Task UnknownCultureFallsBackToTheInvariantName()
    {
        var provider = Create([_root], (_root, Content("Acme", ("da-DK", "Acme DK"))));

        Assert.That(await provider.GetSiteNameAsync(_page, "de-DE"), Is.EqualTo("Acme"));
    }

    [Test]
    public async Task MissingRootGivesNull()
    {
        var provider = Create([_root]);

        Assert.That(await provider.GetSiteNameAsync(_page, null), Is.Null);
    }

    private static IPublishedContent Content(string name, params (string Culture, string Name)[] variants)
    {
        var cultures = variants.ToDictionary(
            v => v.Culture,
            v => new PublishedCultureInfo(v.Culture, v.Name, null, DateTime.UtcNow));
        return Mock.Of<IPublishedContent>(c => c.Name == name && c.Cultures == cultures);
    }

    private static PublishedContentSiteNameProvider Create(Guid[] ancestors, params (Guid Key, IPublishedContent Content)[] published)
    {
        IEnumerable<Guid> keys = ancestors;
        var navigation = new Mock<IDocumentNavigationQueryService>();
        navigation.Setup(n => n.TryGetAncestorsKeys(_page, out keys)).Returns(ancestors.Length > 0);

        var cache = new Mock<IPublishedContentCache>();
        foreach (var (key, content) in published)
        {
            cache.Setup(c => c.GetByIdAsync(key, It.IsAny<bool?>())).ReturnsAsync(content);
        }

        return new PublishedContentSiteNameProvider(navigation.Object, cache.Object);
    }
}
