using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Fields;

// S5: Property topics read the page and its blocks
public class ContentCheckFieldReaderTests
{
    private const string BlockListEditor = "Umbraco.BlockList";

    private static readonly Func<Guid, IContentTypeComposition?> _noTypes = _ => null;

    private static Func<Guid, IContentTypeComposition?> TypeWithProperty(string alias, ContentVariation variation)
    {
        var propertyType = new Mock<IPropertyType>();
        propertyType.SetupGet(p => p.Alias).Returns(alias);
        propertyType.SetupGet(p => p.Variations).Returns(variation);
        var type = new Mock<IContentTypeComposition>();
        type.SetupGet(t => t.CompositionPropertyTypes).Returns([propertyType.Object]);
        return _ => type.Object;
    }

    private static ContentCheckFieldReader CreateReader(params IContentCheckElementSource[] sources)
        => new(new ContentCheckElementSourceCollection(() => sources), Mock.Of<IContentTypeService>(), Mock.Of<ILanguageService>());

    public class HappyPath
    {
        // AC2. Given an item with a Text String, a Textarea and a Rich Text property
        [TestFixture]
        public class GivenEveryPropertyListed
        {
            // When the field reader lists its values
            [Test]
            public void AllThreeListedTheirAliasEditorAlias()
            {
                var snapshot = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                    .SetValue("title", "a")
                    .SetPropertyEditorAlias("title", "Umbraco.TextBox")
                    .SetValue("summary", "b")
                    .SetPropertyEditorAlias("summary", "Umbraco.TextArea")
                    .SetValue("body", "c")
                    .SetPropertyEditorAlias("body", "Umbraco.RichText");

                var values = CreateReader().Read(snapshot, null, null, includeNestedBlocks: true, null, _noTypes);

                Assert.That(
                    values.Select(v => (v.Alias, v.PropertyEditorAlias)),
                    Is.EquivalentTo(new[]
                    {
                        ("title", "Umbraco.TextBox"),
                        ("summary", "Umbraco.TextArea"),
                        ("body", "Umbraco.RichText"),
                    }));
            }
        }

        // AC3. Given Leftover placeholder text running on a cascaded `faqItem` element
        [TestFixture]
        public class GivenCascadedElementOnly
        {
            // When it reads values
            [Test]
            public void ReadsOnlyElementProperties()
            {
                var nested = new ContentCheckElementInstance
                {
                    Key = Guid.NewGuid(),
                    ContentTypeKey = Guid.NewGuid(),
                    ContentTypeAlias = "inner",
                    Values = [new ContentCheckElementPropertyValue { Alias = "innerText", Value = "x" }],
                };
                var element = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "faqItem")
                    .SetValue("answer", "a")
                    .SetValue("items", "raw")
                    .SetPropertyEditorAlias("items", BlockListEditor);
                var reader = CreateReader(new FakeContentCheckElementSource(BlockListEditor, elementInstances: [nested]));

                var values = reader.Read(element, null, null, includeNestedBlocks: false, null, _noTypes);

                Assert.That(values.Select(v => v.Alias), Is.EquivalentTo(new[] { "answer", "items" }));
            }
        }

        // AC4. Given a variant property with "lorem ipsum" in `da-DK` only
        [TestFixture]
        public class GivenVariantValues
        {
            // When Leftover placeholder text runs for `en-US`
            [Test]
            public void Passes()
            {
                var snapshot = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                    .SetValue("body", "lorem ipsum", culture: "da-DK");

                var values = CreateReader().Read(snapshot, "en-US", null, includeNestedBlocks: true, null, _noTypes);

                Assert.That(values, Is.Empty);
            }
        }
    }

    public class SadPath
    {
        // AC5. Given an invariant property with "lorem ipsum"
        [TestFixture]
        public class GivenInvariantValuesInEveryCulture
        {
            // When Leftover placeholder text runs for `da-DK`
            [Test]
            public void Fails()
            {
                var snapshot = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                    .SetValue("body", "lorem ipsum");

                var values = CreateReader().Read(snapshot, "da-DK", null, includeNestedBlocks: true, null, _noTypes);

                Assert.That(values.Select(v => v.Value), Is.EqualTo(new object[] { "lorem ipsum" }));
            }
        }
    }

    // Beyond S5's ACs: the root-only block walk and path (R12) that AC1 depends on.
    [TestFixture]
    public class NestedBlockWalk
    {
        [Test]
        public void ReadsEveryNestedBlockWithItsFullPath()
        {
            var inner = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "faqItem",
                Values = [new ContentCheckElementPropertyValue { Alias = "answer", Value = "lorem ipsum" }],
            };
            var row = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "faqRow",
                Values = [new ContentCheckElementPropertyValue { Alias = "items", PropertyEditorAlias = BlockListEditor, Value = "inner" }],
            };
            var page = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                .SetValue("contentRows", "outer")
                .SetPropertyEditorAlias("contentRows", BlockListEditor);
            var reader = CreateReader(new FakeContentCheckElementSourceByValue(BlockListEditor, new Dictionary<object, IReadOnlyList<ContentCheckElementInstance>>
            {
                ["outer"] = [row],
                ["inner"] = [inner],
            }));

            var answer = reader.Read(page, null, null, includeNestedBlocks: true, null, _noTypes).Single(v => v.Alias == "answer");

            Assert.That(
                answer.Path.Select(s => (s.PropertyAlias, s.ElementKey, s.Index)),
                Is.EqualTo(new[] { ("contentRows", row.Key, 1), ("items", inner.Key, 1) }));
        }
    }

    // R13: reads narrow by each property's variance, with the default-language fallback for nested blocks.
    [TestFixture]
    public class VarianceNarrowing
    {
        [Test]
        public void SegmentRunListsASegmentVaryingPropertyOnceWithTheSegmentValue()
        {
            var types = TypeWithProperty("body", ContentVariation.Segment);
            var page = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                .SetValue("body", "default")
                .SetValue("body", "segment x", segment: "x");

            var values = CreateReader().Read(page, null, "x", includeNestedBlocks: true, null, types);

            Assert.That(values.Select(v => v.Value), Is.EqualTo(new object[] { "segment x" }));
        }

        [Test]
        public void NullCultureRunReadsACultureVariantNestedValueInTheDefaultLanguage()
        {
            var block = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = Guid.NewGuid(),
                ContentTypeAlias = "faqItem",
                Values =
                [
                    new ContentCheckElementPropertyValue { Alias = "answer", Culture = "en-US", Value = "english" },
                    new ContentCheckElementPropertyValue { Alias = "answer", Culture = "da-DK", Value = "dansk" },
                ],
            };
            var page = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                .SetValue("rows", "raw")
                .SetPropertyEditorAlias("rows", BlockListEditor);
            var reader = CreateReader(new FakeContentCheckElementSource(BlockListEditor, elementInstances: [block]));

            var values = reader.Read(page, null, null, includeNestedBlocks: true, "en-US", TypeWithProperty("answer", ContentVariation.Culture));

            Assert.That(values.Where(v => v.Alias == "answer").Select(v => v.Value), Is.EqualTo(new object[] { "english" }));
        }

        [TestCase(null, "english")]
        [TestCase("da-DK", "dansk")]
        public async Task ReadAsyncLooksUpTheDefaultLanguageAndTheElementTypeOnlyWhenTheRunHasNoCulture(string? runCulture, string expected)
        {
            var typeKey = Guid.NewGuid();
            var block = new ContentCheckElementInstance
            {
                Key = Guid.NewGuid(),
                ContentTypeKey = typeKey,
                ContentTypeAlias = "faqItem",
                Values =
                [
                    new ContentCheckElementPropertyValue { Alias = "answer", Culture = "en-US", Value = "english" },
                    new ContentCheckElementPropertyValue { Alias = "answer", Culture = "da-DK", Value = "dansk" },
                ],
            };
            var propertyType = new Mock<IPropertyType>();
            propertyType.SetupGet(p => p.Alias).Returns("answer");
            propertyType.SetupGet(p => p.Variations).Returns(ContentVariation.Culture);
            var type = new Mock<IContentType>();
            type.SetupGet(t => t.CompositionPropertyTypes).Returns([propertyType.Object]);
            var types = new Mock<IContentTypeService>();
            types.Setup(t => t.Get(typeKey)).Returns(type.Object);
            var languages = new Mock<ILanguageService>();
            languages.Setup(l => l.GetDefaultIsoCodeAsync()).Returns(Task.FromResult("en-US"));
            var reader = new ContentCheckFieldReader(
                new ContentCheckElementSourceCollection(() => [new FakeContentCheckElementSource(BlockListEditor, elementInstances: [block])]),
                types.Object,
                languages.Object);
            var page = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                .SetValue("rows", "raw")
                .SetPropertyEditorAlias("rows", BlockListEditor);

            var values = await reader.ReadAsync(new ContentCheckContext { Content = page, Culture = runCulture });

            Assert.That(values.Where(v => v.Alias == "answer").Select(v => v.Value), Is.EqualTo(new object[] { expected }));
        }
    }
}
