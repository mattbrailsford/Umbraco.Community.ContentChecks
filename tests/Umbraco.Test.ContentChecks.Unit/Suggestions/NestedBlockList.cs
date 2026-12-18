using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Umbraco.AI.Core.PropertyValueOperations;
using Umbraco.AI.Core.PropertyValueOperations.Handlers;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// A real two-level Block List value (Content Rows, then a FAQ block, then FAQ items) and the real
/// Umbraco.AI dispatcher over faked content types, to place a value in it.
/// </summary>
internal sealed class NestedBlockList
{
    private readonly Guid _pageTypeKey = Guid.NewGuid();
    private readonly Guid _faqTypeKey = Guid.NewGuid();
    private readonly Guid _itemTypeKey = Guid.NewGuid();
    private readonly Guid _faqKey = Guid.NewGuid();
    private readonly Guid _itemKey = Guid.NewGuid();
    private readonly Guid _otherItemKey = Guid.NewGuid();

    public NestedBlockList()
    {
        var types = new Mock<IContentTypeService>();
        Register(types, _pageTypeKey, PropertyType("contentRows", "Umbraco.BlockList"));
        Register(types, _faqTypeKey, PropertyType("items", "Umbraco.BlockList"));
        Register(types, _itemTypeKey, PropertyType("answer", "Umbraco.TextBox"));

        var contentType = new Mock<ISimpleContentType>();
        contentType.Setup(t => t.Key).Returns(_pageTypeKey);
        contentType.Setup(t => t.Variations).Returns(ContentVariation.Nothing);
        var page = new Mock<IContent>();
        page.Setup(p => p.ContentType).Returns(contentType.Object);
        page.Setup(p => p.Name).Returns("Page");
        Page = page.Object;

        Dispatcher = new AIPropertyValueDispatcher(
            new AIPropertyValueHandlerCollection(() => [new BlockListPropertyValueHandler(types.Object)]),
            new Mock<IPropertyEditorSchemaService>().Object,
            types.Object,
            new Mock<IMediaTypeService>().Object,
            new Mock<IDataTypeService>().Object,
            new Mock<IAIPropertyDefaultValueProvider>().Object,
            NullLogger<AIPropertyValueDispatcher>.Instance);
    }

    public IContent Page { get; }

    public IAIPropertyValueDispatcher Dispatcher { get; }

    public IReadOnlyList<ContentCheckLocationStep> Path =>
    [
        new() { PropertyAlias = "contentRows", ElementKey = _faqKey },
        new() { PropertyAlias = "items", ElementKey = _itemKey },
    ];

    public string RootValue
    {
        get
        {
            var items = Envelope(
                (_itemKey, _itemTypeKey, "answer", JsonValue.Create("Old answer")),
                (_otherItemKey, _itemTypeKey, "answer", JsonValue.Create("Ask us.")));
            return Envelope((_faqKey, _faqTypeKey, "items", items)).ToJsonString();
        }
    }

    public string? AnswerIn(string? rootValue) => AnswerOf(rootValue, _itemKey);

    public string? OtherAnswerIn(string? rootValue) => AnswerOf(rootValue, _otherItemKey);

    private static IPropertyType PropertyType(string alias, string editorAlias)
    {
        var type = new Mock<IPropertyType>();
        type.Setup(t => t.Alias).Returns(alias);
        type.Setup(t => t.PropertyEditorAlias).Returns(editorAlias);
        type.Setup(t => t.Variations).Returns(ContentVariation.Nothing);
        return type.Object;
    }

    private static void Register(Mock<IContentTypeService> service, Guid key, IPropertyType property)
    {
        var contentType = new Mock<IContentType>();
        contentType.Setup(t => t.Key).Returns(key);
        contentType.Setup(t => t.CompositionPropertyTypes).Returns([property]);
        service.Setup(s => s.Get(key)).Returns(contentType.Object);
    }

    private static JsonObject Envelope(params (Guid Key, Guid TypeKey, string Alias, JsonNode Value)[] blocks)
        => new()
        {
            ["layout"] = new JsonObject
            {
                ["Umbraco.BlockList"] = new JsonArray(blocks.Select(b => (JsonNode)new JsonObject { ["contentKey"] = b.Key }).ToArray()),
            },
            ["contentData"] = new JsonArray(blocks.Select(b => (JsonNode)new JsonObject
            {
                ["key"] = b.Key,
                ["contentTypeKey"] = b.TypeKey,
                ["values"] = new JsonArray(new JsonObject
                {
                    ["alias"] = b.Alias,
                    ["value"] = b.Value,
                    ["culture"] = null,
                    ["segment"] = null,
                }),
            }).ToArray()),
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(),
        };

    public JsonNode? AnswerNodeIn(string? rootValue) => AnswerNodeOf(rootValue, _itemKey);

    private string? AnswerOf(string? rootValue, Guid itemKey)
        => AnswerNodeOf(rootValue, itemKey)?.GetValue<string>();

    private JsonNode? AnswerNodeOf(string? rootValue, Guid itemKey)
    {
        var root = JsonNode.Parse(rootValue!)!;
        var faq = root["contentData"]!.AsArray().First(b => b!["key"]!.GetValue<Guid>() == _faqKey)!;
        var items = faq["values"]![0]!["value"]!;
        var item = items["contentData"]!.AsArray().First(b => b!["key"]!.GetValue<Guid>() == itemKey)!;
        return item["values"]![0]!["value"];
    }
}
