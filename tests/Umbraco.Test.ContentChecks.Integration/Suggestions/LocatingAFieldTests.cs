using System.Text.Json.Nodes;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Builders.Extensions;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// Finding a field on a page, by the path of blocks leading to it, with what a suggestion needs to know
/// about it (SF1 AC5, SF2 AC4).
/// </summary>
public class LocatingAFieldTests
{
    private abstract class LocatorScenario : SuggestionScenario
    {
        protected ContentCheckFieldLocator Locator => new(
            GetRequiredService<ContentCheckElementSourceCollection>(),
            GetRequiredService<IContentTypeService>(),
            GetRequiredService<IPropertyEditorSchemaService>(),
            GetRequiredService<ILanguageService>());

        protected static ContentCheckLocationStep Step(string alias, Guid key) => new() { PropertyAlias = alias, ElementKey = key };
    }

    [TestFixture]
    private class GivenATextboxWithAMaxLengthOf60 : LocatorScenario
    {
        private ContentCheckFieldLookupResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            var dataTypeService = GetRequiredService<IDataTypeService>();
            var dataType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.TextBox],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                ConfigurationData = new Dictionary<string, object> { ["maxChars"] = 60 },
                Name = "Short text",
                DatabaseType = ValueStorageType.Nvarchar,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await dataTypeService.CreateAsync(dataType, Constants.Security.SuperUserKey);

            var pageType = new ContentTypeBuilder()
                .WithAlias("shortPage")
                .WithName("Short page")
                .AddPropertyType()
                .WithAlias("headline")
                .WithName("Headline")
                .WithDataTypeId(dataType.Id)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            var page = new ContentBuilder().WithContentType(pageType).WithName("Short").Build();
            ContentService.Save(page);

            _result = await Locator.FindFieldAsync(page, "headline", [], "Hello", null, null);
        }

        [Test]
        public void ItIsFound() => Assert.That(_result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));

        [Test]
        public void TheMaxLengthIs60() => Assert.That(_result.Field!.MaxLength, Is.EqualTo(60));

        [Test]
        public void TheValueIsTheOneGiven() => Assert.That(_result.Field!.Value, Is.EqualTo("Hello"));

        [Test]
        public void TheEditorIsTextbox() => Assert.That(_result.Field!.EditorAlias, Is.EqualTo(Constants.PropertyEditors.Aliases.TextBox));
    }

    [TestFixture]
    private class GivenTheSimplePage : LocatorScenario
    {
        [SetUp]
        public async Task SetUp() => await CreatePageAsync("Saved title");

        [Test]
        public async Task ATextboxWithNoLimitHasNoMaxLength()
        {
            var result = await Locator.FindFieldAsync(Page, "title", [], "x", null, null);
            Assert.That(result.Field!.MaxLength, Is.Null);
        }

        [Test]
        public async Task ARichTextFieldIsSupported()
        {
            var result = await Locator.FindFieldAsync(Page, "bodyText", [], "<p>x</p>", null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));
        }

        [Test]
        public async Task AnUnknownPropertyIsNotFound()
        {
            var result = await Locator.FindFieldAsync(Page, "nope", [], "x", null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.NotFound));
        }
    }

    [TestFixture]
    private class GivenATextareaAndAContentPicker : LocatorScenario
    {
        private IContent _page = null!;

        [SetUp]
        public async Task SetUp()
        {
            var picker = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.ContentPicker],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                Name = "Picker",
                DatabaseType = ValueStorageType.Nvarchar,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(picker, Constants.Security.SuperUserKey);

            var pageType = new ContentTypeBuilder()
                .WithAlias("mixedPage")
                .WithName("Mixed page")
                .AddPropertyType()
                .WithAlias("summary")
                .WithName("Summary")
                .WithDataTypeId(Constants.DataTypes.Textarea)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextArea)
                .Done()
                .AddPropertyType()
                .WithAlias("related")
                .WithName("Related")
                .WithDataTypeId(picker.Id)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.ContentPicker)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            _page = new ContentBuilder().WithContentType(pageType).WithName("Mixed").Build();
            ContentService.Save(_page);
        }

        [Test]
        public async Task ATextareaIsSupported()
        {
            var result = await Locator.FindFieldAsync(_page, "summary", [], "x", null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));
        }

        [Test]
        public async Task AContentPickerIsUnsupported()
        {
            var result = await Locator.FindFieldAsync(_page, "related", [], "x", null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Unsupported));
        }
    }

    [TestFixture]
    private class GivenARichTextFieldInsideABlock : LocatorScenario
    {
        private static readonly Guid _noteKey = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
        private IContent _page = null!;
        private Guid _noteTypeKey;

        [SetUp]
        public async Task SetUp()
        {
            var noteType = new ContentTypeBuilder()
                .WithAlias("note")
                .WithName("Note")
                .WithIsElement(true)
                .AddPropertyType()
                .WithAlias("body")
                .WithName("Body")
                .WithDataTypeId(Constants.DataTypes.RichtextEditor)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.RichText)
                .WithValueStorageType(ValueStorageType.Ntext)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(noteType, Constants.Security.SuperUserKey);
            _noteTypeKey = noteType.Key;

            var listType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.BlockList],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                ConfigurationData = new Dictionary<string, object>
                {
                    ["blocks"] = new BlockListConfiguration.BlockConfiguration[] { new() { ContentElementTypeKey = noteType.Key } },
                },
                Name = "Notes",
                DatabaseType = ValueStorageType.Ntext,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(listType, Constants.Security.SuperUserKey);

            var pageType = new ContentTypeBuilder()
                .WithAlias("notePage")
                .WithName("Note page")
                .AddPropertyType()
                .WithAlias("notes")
                .WithName("Notes")
                .WithDataTypeId(listType.Id)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            _page = new ContentBuilder().WithContentType(pageType).WithName("Notes").Build();
            ContentService.Save(_page);
        }

        [Test]
        public async Task ItsValueIsReturnedAsStoredText()
        {
            var notes = new JsonObject
            {
                ["layout"] = new JsonObject
                {
                    [Constants.PropertyEditors.Aliases.BlockList] = new JsonArray(new JsonObject { ["contentKey"] = _noteKey }),
                },
                ["contentData"] = new JsonArray(new JsonObject
                {
                    ["key"] = _noteKey,
                    ["contentTypeKey"] = _noteTypeKey,
                    ["values"] = new JsonArray(new JsonObject
                    {
                        ["alias"] = "body",
                        ["value"] = new JsonObject { ["markup"] = "<p>Hi</p>", ["blocks"] = null },
                        ["culture"] = null,
                        ["segment"] = null,
                    }),
                }),
                ["settingsData"] = new JsonArray(),
                ["expose"] = new JsonArray(new JsonObject { ["contentKey"] = _noteKey, ["culture"] = null, ["segment"] = null }),
            }.ToJsonString();

            var result = await Locator.FindFieldAsync(_page, "body", [Step("notes", _noteKey)], notes, null, null);

            Assert.Multiple(() =>
            {
                Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));
                Assert.That(result.Field!.Value, Does.Contain("Hi"));
            });
        }
    }

    [TestFixture]
    private class GivenARichTextSiblingFieldOnThePage : LocatorScenario
    {
        private ContentCheckFieldLookupResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            await CreatePageAsync("A title");
            Page.SetValue("bodyText", "{\"markup\":\"<p>Hello <strong>world</strong></p>\",\"blocks\":{}}");
            Page.SetValue("author", "Use <brand> here");
            ContentService.Save(Page);

            _result = await Locator.FindFieldAsync(Page, "title", [], "A title", null, null);
        }

        [Test]
        public void ItsTextHasNoMarkupOrJson()
            => Assert.That(_result.Field!.OtherFields!.Select(f => (f.Key, f.Value)), Does.Contain(("Body text", "Hello world")));

        [Test]
        public void ATextboxSiblingKeepsItsAngleBrackets()
            => Assert.That(_result.Field!.OtherFields!.Select(f => (f.Key, f.Value)), Does.Contain(("Author", "Use <brand> here")));
    }

    [TestFixture]
    private class GivenARichTextSiblingInsideABlock : LocatorScenario
    {
        private static readonly Guid _noteKey = Guid.Parse("00000000-0000-0000-0000-0000000000a2");
        private ContentCheckFieldLookupResult _result = null!;

        [SetUp]
        public async Task SetUp()
        {
            var noteType = new ContentTypeBuilder()
                .WithAlias("note")
                .WithName("Note")
                .WithIsElement(true)
                .AddPropertyType()
                .WithAlias("heading")
                .WithName("Heading")
                .WithDataTypeId(Constants.DataTypes.Textbox)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.TextBox)
                .WithValueStorageType(ValueStorageType.Nvarchar)
                .Done()
                .AddPropertyType()
                .WithAlias("body")
                .WithName("Body")
                .WithDataTypeId(Constants.DataTypes.RichtextEditor)
                .WithPropertyEditorAlias(Constants.PropertyEditors.Aliases.RichText)
                .WithValueStorageType(ValueStorageType.Ntext)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(noteType, Constants.Security.SuperUserKey);

            var listType = new DataType(
                GetRequiredService<PropertyEditorCollection>()[Constants.PropertyEditors.Aliases.BlockList],
                GetRequiredService<IConfigurationEditorJsonSerializer>())
            {
                ConfigurationData = new Dictionary<string, object>
                {
                    ["blocks"] = new BlockListConfiguration.BlockConfiguration[] { new() { ContentElementTypeKey = noteType.Key } },
                },
                Name = "Notes",
                DatabaseType = ValueStorageType.Ntext,
                ParentId = Constants.System.Root,
                CreateDate = DateTime.UtcNow,
            };
            await GetRequiredService<IDataTypeService>().CreateAsync(listType, Constants.Security.SuperUserKey);

            var pageType = new ContentTypeBuilder()
                .WithAlias("notePage")
                .WithName("Note page")
                .AddPropertyType()
                .WithAlias("notes")
                .WithName("Notes")
                .WithDataTypeId(listType.Id)
                .Done()
                .Build();
            await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
            var page = new ContentBuilder().WithContentType(pageType).WithName("Notes").Build();
            ContentService.Save(page);

            var notes = new JsonObject
            {
                ["layout"] = new JsonObject
                {
                    [Constants.PropertyEditors.Aliases.BlockList] = new JsonArray(new JsonObject { ["contentKey"] = _noteKey }),
                },
                ["contentData"] = new JsonArray(new JsonObject
                {
                    ["key"] = _noteKey,
                    ["contentTypeKey"] = noteType.Key,
                    ["values"] = new JsonArray(
                        new JsonObject { ["alias"] = "heading", ["value"] = "Hi", ["culture"] = null, ["segment"] = null },
                        new JsonObject
                        {
                            ["alias"] = "body",
                            ["value"] = new JsonObject { ["markup"] = "<p>Hello <strong>world</strong></p>", ["blocks"] = null },
                            ["culture"] = null,
                            ["segment"] = null,
                        }),
                }),
                ["settingsData"] = new JsonArray(),
                ["expose"] = new JsonArray(new JsonObject { ["contentKey"] = _noteKey, ["culture"] = null, ["segment"] = null }),
            }.ToJsonString();

            _result = await Locator.FindFieldAsync(page, "heading", [Step("notes", _noteKey)], notes, null, null);
        }

        [Test]
        public void ItsTextHasNoMarkupOrJson()
            => Assert.That(_result.Field!.OtherFields!.Select(f => (f.Key, f.Value)), Is.EqualTo(new[] { ("Body", "Hello world") }));
    }

    [TestFixture]
    private class GivenAnFaqAnswerTwoBlocksDeep : LocatorScenario
    {
        private static readonly Guid _faqKey = Guid.Parse("00000000-0000-0000-0000-0000000000f1");

        [SetUp]
        public async Task SetUp() => await CreateFaqPageAsync();

        [Test]
        public async Task ItIsFoundByItsPath()
        {
            var result = await Locator.FindFieldAsync(
                Page, "answer", [Step("contentRows", _faqKey), Step("items", FaqItemKey)], ContentRowsWithAnAnswer("Yes"), null, null);

            Assert.Multiple(() =>
            {
                Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.Found));
                Assert.That(result.Field!.Value, Is.EqualTo("Yes"));
                Assert.That(result.Field.PropertyAlias, Is.EqualTo("answer"));
            });
        }

        [Test]
        public async Task AnUnknownBlockKeyIsNotFound()
        {
            var result = await Locator.FindFieldAsync(
                Page, "answer", [Step("contentRows", _faqKey), Step("items", Guid.NewGuid())], ContentRowsWithAnAnswer("Yes"), null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.NotFound));
        }

        [Test]
        public async Task AnUnknownFieldInTheBlockIsNotFound()
        {
            var result = await Locator.FindFieldAsync(
                Page, "missing", [Step("contentRows", _faqKey), Step("items", FaqItemKey)], ContentRowsWithAnAnswer("Yes"), null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.NotFound));
        }

        [Test]
        public async Task ABlockThatIsNotInTheGivenValueIsNotFound()
        {
            var result = await Locator.FindFieldAsync(
                Page, "answer", [Step("contentRows", _faqKey), Step("items", FaqItemKey)], null, null, null);
            Assert.That(result.Status, Is.EqualTo(ContentCheckFieldLookupStatus.NotFound));
        }
    }
}
