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
}
