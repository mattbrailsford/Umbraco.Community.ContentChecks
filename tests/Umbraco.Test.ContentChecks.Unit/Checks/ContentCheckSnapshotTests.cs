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
}
