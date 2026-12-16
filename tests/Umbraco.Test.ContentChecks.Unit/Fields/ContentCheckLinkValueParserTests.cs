using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Fields;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Fields;

// S10 framework / S4 AC5: link targets reads Content, Multinode, Multi URL, Media and Rich Text pickers
public class ContentCheckLinkValueParserTests
{
    private const string ContentPicker = "Umbraco.ContentPicker";
    private const string MultiNode = "Umbraco.MultiNodeTreePicker";
    private const string MultiUrl = "Umbraco.MultiUrlPicker";
    private const string MediaPicker = "Umbraco.MediaPicker3";
    private const string RichText = "Umbraco.RichText";

    private static readonly Guid _a = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid _b = Guid.Parse("22222222-2222-2222-2222-222222222222");

    public class HappyPath
    {
        [TestFixture]
        public class GivenContentPickerUdi
        {
            [Test]
            public void ReadsDocument()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(ContentPicker, $"umb://document/{_a:N}"),
                    Is.EqualTo(new[] { ContentCheckLinkReference.ForDocument(_a) }));

            [Test]
            public void ReadsPlainGuid()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(ContentPicker, _a.ToString()),
                    Is.EqualTo(new[] { ContentCheckLinkReference.ForDocument(_a) }));
        }

        [TestFixture]
        public class GivenMultinodeValue
        {
            [Test]
            public void ReadsDocumentsAndMediaAndIgnoresTheRest()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(
                        MultiNode,
                        $"umb://document/{_a:N}, umb://media/{_b:N},umb://member/{_a:N},junk"),
                    Is.EqualTo(new[] { ContentCheckLinkReference.ForDocument(_a), ContentCheckLinkReference.ForMedia(_b) }));
        }

        [TestFixture]
        public class GivenMultiUrlValue
        {
            private const string Json = """
                [
                  {"icon":"icon-document","name":"Home","published":true,"queryString":"","target":"_blank","trashed":false,"udi":"umb://document/11111111111111111111111111111111","unique":"11111111-1111-1111-1111-111111111111","url":"/","type":"document"},
                  {"icon":"icon-picture","name":"Logo","published":true,"queryString":"","target":null,"trashed":false,"udi":"umb://media/22222222222222222222222222222222","unique":"22222222-2222-2222-2222-222222222222","url":"/media/logo.png","type":"media"},
                  {"icon":"icon-link","name":"Docs","queryString":"?a=1","target":null,"trashed":false,"url":"https://example.com/x","type":"external"},
                  {"icon":"icon-document","name":"Old","udi":"umb://document/11111111111111111111111111111111","url":"/old/"},
                  {"icon":"icon-document","name":"Deleted","queryString":"","trashed":true,"url":"/gone/","type":"document"},
                  {"name":"none"}
                ]
                """;

            [Test]
            public void ReadsEachEntryFromString()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(MultiUrl, Json),
                    Is.EqualTo(new[]
                    {
                        ContentCheckLinkReference.ForDocument(_a),
                        ContentCheckLinkReference.ForMedia(_b),
                        ContentCheckLinkReference.ForExternal("https://example.com/x?a=1"),
                        ContentCheckLinkReference.ForDocument(_a),
                    }));

            [Test]
            public void ReadsFromJsonElement()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(MultiUrl, JsonDocument.Parse(Json).RootElement),
                    Has.Count.EqualTo(4));

            [Test]
            public void ReadsFromJsonNode()
                => Assert.That(ContentCheckLinkValueParser.Parse(MultiUrl, JsonNode.Parse(Json)), Has.Count.EqualTo(4));
        }

        [TestFixture]
        public class GivenMediaPickerValue
        {
            [Test]
            public void ReadsMediaKeyNotItemKey()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(
                        MediaPicker,
                        $$"""[{"key":"{{_a}}","mediaKey":"{{_b}}","mediaTypeAlias":"Image"}]"""),
                    Is.EqualTo(new[] { ContentCheckLinkReference.ForMedia(_b) }));
        }

        [TestFixture]
        public class GivenRichTextValue
        {
            private static readonly string _markup = (
                """<p><a href="/{localLink:AAA}" type="document">a</a> <a href="/{localLink:BBB}" type="media">b</a> """
                + """<a href="%7BlocalLink:AAA%7D" type="document">p</a> <a href="{localLink:umb://media/AAN}">c</a> """
                + """<a href="{localLink:umb://document/BBN}">d</a> <a href="/{localLink:BBB}#frag" type="document">f</a> """
                + """<img src="/media/x.jpg" alt="" data-udi="umb://media/AAN" /> """
                + """<a href="https://example.com/?a=1&amp;b=2" target="_blank" rel="noopener">e</a> <a href="mailto:x@y.z">m</a> """
                + """<a href="tel:1">t</a> <a href="#top">h</a> <a href="/about">r</a></p>""")
                .Replace("AAA", _a.ToString()).Replace("BBB", _b.ToString())
                .Replace("AAN", _a.ToString("N")).Replace("BBN", _b.ToString("N"));

            private static readonly ContentCheckLinkReference[] _expected =
            [
                ContentCheckLinkReference.ForDocument(_a),
                ContentCheckLinkReference.ForMedia(_b),
                ContentCheckLinkReference.ForDocument(_a),
                ContentCheckLinkReference.ForMedia(_a),
                ContentCheckLinkReference.ForDocument(_b),
                ContentCheckLinkReference.ForDocument(_b),
                ContentCheckLinkReference.ForMedia(_a),
                ContentCheckLinkReference.ForExternal("https://example.com/?a=1&b=2"),
                ContentCheckLinkReference.ForExternal("/about"),
            ];

            [Test]
            public void ReadsPlainMarkup()
                => Assert.That(ContentCheckLinkValueParser.Parse(RichText, _markup), Is.EqualTo(_expected));

            [Test]
            public void ReadsMarkupFromJsonString()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(RichText, new JsonObject { ["markup"] = _markup, ["blocks"] = new JsonObject() }.ToJsonString()),
                    Is.EqualTo(_expected));

            [Test]
            public void ReadsMarkupFromTypedObject()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(RichText, new { Markup = _markup }),
                    Is.EqualTo(_expected));
        }
    }

    public class EdgeCases
    {
        [TestFixture]
        public class GivenValuesThatCannotBeRead
        {
            [TestCase(ContentPicker, null)]
            [TestCase(ContentPicker, "")]
            [TestCase(ContentPicker, "umb://media/11111111111111111111111111111111")]
            [TestCase(MultiNode, "junk")]
            [TestCase(MultiUrl, "[not json")]
            [TestCase(MultiUrl, "{}")]
            [TestCase(MediaPicker, "[{\"mediaKey\":\"nope\"}]")]
            [TestCase(RichText, "")]
            [TestCase(MultiUrl, "[{\"type\":\"document\",\"url\":\"/gone/\"}]")]
            [TestCase(RichText, "{ not json")]
            [TestCase("Umbraco.TextBox", "umb://document/11111111111111111111111111111111")]
            [TestCase(null, "umb://document/11111111111111111111111111111111")]
            public void ReturnsNothing(string? editor, string? value)
                => Assert.That(ContentCheckLinkValueParser.Parse(editor, value), Is.Empty);

            [Test]
            public void ReturnsNothingForAnObjectThatCannotBeSerialized()
                => Assert.That(ContentCheckLinkValueParser.Parse(MultiUrl, new Throwing()), Is.Empty);

            [Test]
            public void ReturnsNothingForADefaultJsonElement()
                            => Assert.That(ContentCheckLinkValueParser.Parse(MultiUrl, default(JsonElement)), Is.Empty);

            [Test]
            public void ReturnsNothingForJsonWithADuplicateKey()
                => Assert.That(
                    ContentCheckLinkValueParser.Parse(MediaPicker, """[{"mediaKey":"11111111-1111-1111-1111-111111111111","mediaKey":"22222222-2222-2222-2222-222222222222"}]"""),
                    Is.Empty.Or.Count.EqualTo(1));

            private sealed class Throwing
            {
                public string Name => throw new InvalidOperationException("boom");
            }
        }
    }
}
