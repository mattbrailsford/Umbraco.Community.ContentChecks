using System.Text.Json;
using System.Text.Json.Nodes;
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
                    new ContentCheckElementPropertyValue { Alias = "title", Culture = "da-DK", Value = "danish title" },
                    new ContentCheckElementPropertyValue { Alias = "title", Culture = "en-US", Value = "english title" },
                ],
            };
            _snapshot = new ContentCheckElementInstanceSnapshot(instance, 1, elementType.Object, "en-US");
        }

        [Test]
        public void TheInvariantFieldIsReadInvariantWhenACultureIsGiven()
            => Assert.That(_snapshot.GetValue<string>("shared", "en-US"), Is.EqualTo("shared value"));

        [Test]
        public void TheVariantFieldIsReadInTheGivenCulture()
            => Assert.That(_snapshot.GetValue<string>("title", "en-US"), Is.EqualTo("english title"));

        [Test]
        public void TheVariantFieldFallsBackToTheDefaultLanguageWhenNoCultureIsGiven()
            => Assert.That(_snapshot.GetValue<string>("title"), Is.EqualTo("english title"));

        [Test]
        public void TheVariantFieldIsEmptyInAnotherCulture()
            => Assert.That(_snapshot.GetValue<string>("title", "sv-SE"), Is.Null);
    }

    [TestFixture]
    public class GivenABlockWithASegmentVariantField
    {
        private ContentCheckElementInstanceSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var plain = new Mock<IPropertyType>();
            plain.Setup(t => t.Alias).Returns("plain");
            plain.Setup(t => t.Variations).Returns(ContentVariation.Nothing);
            var teaser = new Mock<IPropertyType>();
            teaser.Setup(t => t.Alias).Returns("teaser");
            teaser.Setup(t => t.Variations).Returns(ContentVariation.Segment);
            var elementType = new Mock<IContentTypeComposition>();
            elementType.Setup(t => t.CompositionPropertyTypes).Returns([plain.Object, teaser.Object]);

            var instance = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "hero",
                Values =
                [
                    new ContentCheckElementPropertyValue { Alias = "plain", Value = "plain value" },
                    new ContentCheckElementPropertyValue { Alias = "teaser", Segment = "mobile", Value = "mobile teaser" },
                ],
            };
            _snapshot = new ContentCheckElementInstanceSnapshot(instance, 1, elementType.Object);
        }

        [Test]
        public void TheNonSegmentFieldIsReadWhenASegmentIsGiven()
            => Assert.That(_snapshot.GetValue<string>("plain", segment: "mobile"), Is.EqualTo("plain value"));

        [Test]
        public void TheSegmentFieldIsReadInTheGivenSegment()
            => Assert.That(_snapshot.GetValue<string>("teaser", segment: "mobile"), Is.EqualTo("mobile teaser"));

        [Test]
        public void TheSegmentFieldIsEmptyInAnotherSegment()
            => Assert.That(_snapshot.GetValue<string>("teaser", segment: "desktop"), Is.Null);
    }

    // Umbraco reads a block's Rich Text value as a JSON object, not as text; a check that asks for
    // text (the Required property check) must still see it as a value.
    [TestFixture]
    public class GivenABlockWhoseRichTextValueIsAJsonObject
    {
        private ContentCheckElementInstanceSnapshot _snapshot = null!;

        [SetUp]
        public void SetUp()
        {
            var instance = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "richTextRow",
                Values =
                [
                    new ContentCheckElementPropertyValue { Alias = "node", Value = JsonNode.Parse("{\"markup\":\"<p>Hi</p>\"}") },
                    new ContentCheckElementPropertyValue { Alias = "element", Value = JsonDocument.Parse("{\"markup\":\"<p>Hi</p>\"}").RootElement },
                    new ContentCheckElementPropertyValue { Alias = "text", Value = JsonDocument.Parse("\"plain\"").RootElement },
                ],
            };
            _snapshot = new ContentCheckElementInstanceSnapshot(instance, 1);
        }

        [Test]
        public void ANodeIsReadAsItsJsonText()
            => Assert.That(JsonNode.Parse(_snapshot.GetValue<string>("node")!)!["markup"]!.GetValue<string>(), Is.EqualTo("<p>Hi</p>"));

        [Test]
        public void AnElementIsReadAsItsJsonText()
            => Assert.That(_snapshot.GetValue<string>("element"), Is.EqualTo("{\"markup\":\"<p>Hi</p>\"}"));

        [Test]
        public void ATextElementIsReadAsItsText()
            => Assert.That(_snapshot.GetValue<string>("text"), Is.EqualTo("plain"));
    }
}
