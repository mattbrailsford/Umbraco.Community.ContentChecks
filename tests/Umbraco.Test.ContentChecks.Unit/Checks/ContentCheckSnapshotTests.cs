using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

public class ContentCheckSnapshotTests
{
    [TestFixture]
    public class GivenAContentItemWithAMetaDescriptionProperty
    {
        private ContentCheckSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var propertyType = new Mock<IPropertyType>();
            propertyType.Setup(t => t.Name).Returns("Meta Description");
            var property = new Mock<IProperty>();
            property.Setup(p => p.PropertyType).Returns(propertyType.Object);

            var properties = new Mock<IPropertyCollection>();
            IProperty? found = property.Object;
            properties.Setup(p => p.TryGetValue("metaDescription", out found)).Returns(true);
            IProperty? missing = null;
            properties.Setup(p => p.TryGetValue("nope", out missing)).Returns(false);

            var content = new Mock<IContent>();
            content.Setup(c => c.Properties).Returns(properties.Object);
            _snapshot = new ContentCheckSnapshot(content.Object);
        }

        [Test]
        public void TheDisplayNameIsThePropertyTypesName()
            => Assert.That(_snapshot.GetPropertyName("metaDescription"), Is.EqualTo("Meta Description"));

        [Test]
        public void AnUnknownAliasHasNoDisplayName()
            => Assert.That(_snapshot.GetPropertyName("nope"), Is.Null);
    }

    [TestFixture]
    public class GivenAVariantPageWithOneSharedAndOneCultureField
    {
        private ContentCheckSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var content = new Mock<IContent>();
            var properties = new Mock<IPropertyCollection>();
            AddProperty(content, properties, "shared", ContentVariation.Nothing, null, "shared value");
            AddProperty(content, properties, "title", ContentVariation.Culture, "en-US", "english title");
            content.Setup(c => c.Properties).Returns(properties.Object);
            _snapshot = new ContentCheckSnapshot(content.Object);
        }

        [Test]
        public void TheSharedFieldIsReadInvariantWhenACultureIsGiven()
            => Assert.That(_snapshot.GetValue<string>("shared", "en-US"), Is.EqualTo("shared value"));

        [Test]
        public void TheCultureFieldIsReadInTheGivenCulture()
            => Assert.That(_snapshot.GetValue<string>("title", "en-US"), Is.EqualTo("english title"));
    }

    [TestFixture]
    public class GivenAVariantPageWithADifferentNamePerCulture
    {
        private ContentCheckSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var contentType = new Mock<ISimpleContentType>();
            contentType.Setup(t => t.Variations).Returns(ContentVariation.Culture);
            var content = new Mock<IContent>();
            content.Setup(c => c.ContentType).Returns(contentType.Object);
            content.Setup(c => c.Name).Returns("Fallback name");
            content.Setup(c => c.GetCultureName("en-US")).Returns("Home");
            content.Setup(c => c.GetCultureName("da-DK")).Returns("Forside");
            _snapshot = new ContentCheckSnapshot(content.Object);
        }

        [Test]
        public void TheNameIsReadInTheEnglishCulture()
            => Assert.That(_snapshot.GetName("en-US"), Is.EqualTo("Home"));

        [Test]
        public void TheNameIsReadInTheDanishCulture()
            => Assert.That(_snapshot.GetName("da-DK"), Is.EqualTo("Forside"));

        [Test]
        public void NoCultureGivesTheNodeName()
            => Assert.That(_snapshot.GetName(null), Is.EqualTo("Fallback name"));

        [Test]
        public void ACultureWithoutANameGivesNothing()
            => Assert.That(_snapshot.GetName("sv-SE"), Is.Null);
    }

    [TestFixture]
    public class GivenAnInvariantPage
    {
        [Test]
        public void ACultureGivesTheSameValueAsNone()
        {
            var content = new Mock<IContent>();
            var properties = new Mock<IPropertyCollection>();
            AddProperty(content, properties, "title", ContentVariation.Nothing, null, "a title");
            content.Setup(c => c.Properties).Returns(properties.Object);
            var snapshot = new ContentCheckSnapshot(content.Object);

            Assert.That(snapshot.GetValue<string>("title", "en-US"), Is.EqualTo(snapshot.GetValue<string>("title")));
        }
    }

    [TestFixture]
    public class GivenAPageWithAFieldThatDoesNotVaryBySegment
    {
        [Test]
        public void ASegmentGivesTheSameValueAsNone()
        {
            var content = new Mock<IContent>();
            var properties = new Mock<IPropertyCollection>();
            AddProperty(content, properties, "title", ContentVariation.Culture, "en-US", "english title");
            content.Setup(c => c.Properties).Returns(properties.Object);
            var snapshot = new ContentCheckSnapshot(content.Object);

            Assert.That(snapshot.GetValue<string>("title", "en-US", "mobile"), Is.EqualTo("english title"));
        }
    }

    [TestFixture]
    public class GivenAContentItemUpdatedAtAKnownTime
    {
        [Test]
        public void TheStampCarriesTheRuleVersion()
        {
            var content = new Mock<IContent>();
            content.Setup(c => c.UpdateDate).Returns(new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc));

            var stamp = new ContentCheckSnapshot(content.Object).ContentStamp;

            Assert.That(stamp, Is.EqualTo(ContentCheckSnapshot.RuleVersion + new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc).Ticks));
        }

        [Test]
        public void AStampFromBeforeTheRuleVersionIsNotTheCurrentOne()
        {
            var updateDate = new DateTime(2026, 12, 15, 0, 0, 0, DateTimeKind.Utc);
            var content = new Mock<IContent>();
            content.Setup(c => c.UpdateDate).Returns(updateDate);

            var oldFormatStamp = updateDate.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);

            Assert.That(new ContentCheckSnapshot(content.Object).ContentStamp, Is.Not.EqualTo(oldFormatStamp));
        }
    }

    // Only the culture/segment the property really holds returns the value, as in Umbraco.
    private static void AddProperty(
        Mock<IContent> content, Mock<IPropertyCollection> properties, string alias, ContentVariation variation, string? heldCulture, string value)
    {
        var propertyType = new Mock<IPropertyType>();
        propertyType.Setup(t => t.Variations).Returns(variation);
        var property = new Mock<IProperty>();
        property.Setup(p => p.PropertyType).Returns(propertyType.Object);
        IProperty? found = property.Object;
        properties.Setup(p => p.TryGetValue(alias, out found)).Returns(true);
        content.Setup(c => c.GetValue<string>(alias, It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
            .Returns((string _, string? culture, string? segment, bool _) =>
                culture == heldCulture && segment is null ? value : null);
    }
}
