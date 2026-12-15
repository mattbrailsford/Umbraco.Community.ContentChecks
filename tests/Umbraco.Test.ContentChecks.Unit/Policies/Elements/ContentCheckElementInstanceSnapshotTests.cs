using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Policies.Elements;

public class ContentCheckElementInstanceSnapshotTests
{
    [TestFixture]
    public class GivenABlockWhoseElementTypeNamesItsFields
    {
        private ContentCheckElementInstanceSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var propertyType = new Mock<IPropertyType>();
            propertyType.Setup(t => t.Alias).Returns("pageTitle");
            propertyType.Setup(t => t.Name).Returns("Page title");
            var elementType = new Mock<IContentTypeComposition>();
            elementType.Setup(t => t.CompositionPropertyTypes).Returns([propertyType.Object]);

            var instance = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "hero",
                Values = [],
            };
            _snapshot = new ContentCheckElementInstanceSnapshot(instance, 1, elementType.Object);
        }

        [Test]
        public void TheDisplayNameIsThePropertyTypesName()
            => Assert.That(_snapshot.GetPropertyName("pageTitle"), Is.EqualTo("Page title"));

        [Test]
        public void AnUnknownAliasHasNoDisplayName()
            => Assert.That(_snapshot.GetPropertyName("nope"), Is.Null);
    }

    [TestFixture]
    public class GivenABlockWithAnInvariantAndAVariantField
    {
        private ContentCheckElementInstanceSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var shared = new Mock<IPropertyType>();
            shared.Setup(t => t.Alias).Returns("shared");
            shared.Setup(t => t.Variations).Returns(ContentVariation.Nothing);
            var title = new Mock<IPropertyType>();
            title.Setup(t => t.Alias).Returns("title");
            title.Setup(t => t.Variations).Returns(ContentVariation.Culture);
            var elementType = new Mock<IContentTypeComposition>();
            elementType.Setup(t => t.CompositionPropertyTypes).Returns([shared.Object, title.Object]);

            var instance = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "hero",
                Values =
                [
                    new ContentCheckElementPropertyValue { Alias = "shared", Value = "shared value" },
                    new ContentCheckElementPropertyValue { Alias = "title", Culture = "en-US", Value = "english title" },
                ],
            };
            _snapshot = new ContentCheckElementInstanceSnapshot(instance, 1, elementType.Object);
        }

        [Test]
        public void TheInvariantFieldIsReadInvariantWhenACultureIsGiven()
            => Assert.That(_snapshot.GetValue<string>("shared", "en-US"), Is.EqualTo("shared value"));

        [Test]
        public void TheVariantFieldIsReadInTheGivenCulture()
            => Assert.That(_snapshot.GetValue<string>("title", "en-US"), Is.EqualTo("english title"));

        [Test]
        public void TheVariantFieldIsEmptyInAnotherCulture()
            => Assert.That(_snapshot.GetValue<string>("title", "da-DK"), Is.Null);
    }
}
