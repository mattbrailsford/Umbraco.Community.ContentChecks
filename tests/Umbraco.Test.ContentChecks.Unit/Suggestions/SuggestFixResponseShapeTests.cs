using System.Text.Json;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Web.Api.Management.Suggestion.Controllers;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Suggestions;

/// <summary>
/// The shape of the suggestion response's value: a JSON object for Rich Text, the string it is for any other field.
/// </summary>
public class SuggestFixResponseShapeTests
{
    private const string RichTextEditor = "Umbraco.RichText";
    private const string TextboxEditor = "Umbraco.TextBox";

    private static JsonElement ResponseFor(string editorAlias, string? value, string? basedOn)
    {
        var outcome = ContentCheckSuggestionOutcome.ForField(
            editorAlias, ContentCheckSuggestionStatus.Suggested, value, basedOn, "shown", [], [], [], null);
        return JsonSerializer.SerializeToElement(SuggestFixController.ToResponse(outcome), new JsonSerializerOptions(JsonSerializerDefaults.Web));
    }

    [TestFixture]
    public class GivenARichTextSuggestion
    {
        private readonly JsonElement _response = ResponseFor(
            RichTextEditor, "{\"markup\":\"<p>New</p>\",\"blocks\":null}", "{\"markup\":\"<p>Old</p>\",\"blocks\":null}");

        [Test]
        public void TheValueIsAJsonObject()
            => Assert.That(_response.GetProperty("value").ValueKind, Is.EqualTo(JsonValueKind.Object));

        [Test]
        public void TheValueCarriesTheMarkup()
            => Assert.That(_response.GetProperty("value").GetProperty("markup").GetString(), Is.EqualTo("<p>New</p>"));

        [Test]
        public void WhatItWasBasedOnIsAJsonObjectToo()
            => Assert.That(_response.GetProperty("basedOn").GetProperty("markup").GetString(), Is.EqualTo("<p>Old</p>"));
    }

    [TestFixture]
    public class GivenATextboxSuggestionThatLooksLikeJson
    {
        [Test]
        public void TheValueIsAString()
            => Assert.That(ResponseFor(TextboxEditor, "{\"markup\":\"x\"}", null).GetProperty("value").ValueKind, Is.EqualTo(JsonValueKind.String));
    }

    [TestFixture]
    public class GivenOutcomesMadeForAField
    {
        [Test]
        public void RichTextIsMarkedJson()
            => Assert.That(
                ContentCheckSuggestionOutcome.ForField(RichTextEditor, ContentCheckSuggestionStatus.Declined, null, "{}", null, [], [], [], "why").ValueIsJson,
                Is.True);

        [Test]
        public void ATextboxIsNot()
            => Assert.That(
                ContentCheckSuggestionOutcome.ForField(TextboxEditor, ContentCheckSuggestionStatus.Declined, null, "{}", null, [], [], [], "why").ValueIsJson,
                Is.False);
    }
}
