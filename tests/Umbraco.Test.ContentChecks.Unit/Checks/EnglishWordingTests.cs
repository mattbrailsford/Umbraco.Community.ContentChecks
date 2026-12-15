// VIEW-2 — Row text reads like a sentence an editor would say
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

public class EnglishWordingTests
{
    [TestCase("icon", "an icon")]
    [TestCase("Answer", "an Answer")]
    [TestCase("heading", "a heading")]
    [TestCase("metaDescription", "a metaDescription")]
    public void TheArticleFollowsTheFirstLetter(string word, string expected)
        => Assert.That(EnglishWording.WithArticle(word), Is.EqualTo(expected));

    [TestCase("SEO title", "an SEO title")]
    [TestCase("URL", "a URL")]
    [TestCase("FAQ item", "an FAQ item")]
    [TestCase("HTML body", "an HTML body")]
    [TestCase("UI label", "a UI label")]
    [TestCase("user", "a user")]
    [TestCase("unicorn", "a unicorn")]
    [TestCase("hour", "an hour")]
    [TestCase("honest answer", "an honest answer")]
    [TestCase("heir", "an heir")]
    [TestCase("hero", "a hero")]
    [TestCase("unimportant", "an unimportant")]
    [TestCase("uninstalled", "an uninstalled")]
    [TestCase("unit", "a unit")]
    [TestCase("union", "a union")]
    [TestCase("university", "a university")]
    public void TheArticleFollowsTheFirstSound(string word, string expected)
        => Assert.That(EnglishWording.WithArticle(word), Is.EqualTo(expected));

    [TestCase("meta keywords", "meta keywords")]
    [TestCase("tags", "tags")]
    [TestCase("meta description", "a meta description")]
    [TestCase("address", "an address")]
    [TestCase("status", "a status")]
    [TestCase("analysis", "an analysis")]
    [TestCase("class", "a class")]
    public void APluralNameTakesNoArticle(string name, string expected)
        => Assert.That(EnglishWording.WithArticle(name), Is.EqualTo(expected));

    [TestCase("card", "cards")]
    [TestCase("image block", "image blocks")]
    [TestCase("category", "categories")]
    [TestCase("key", "keys")]
    [TestCase("box", "boxes")]
    [TestCase("class", "classes")]
    [TestCase("search", "searches")]
    public void ThePluralFollowsThePlainRules(string singular, string expected)
        => Assert.That(EnglishWording.Plural(singular), Is.EqualTo(expected));

    [TestCase("Meta Description", "meta description")]
    [TestCase("SEO Title", "SEO title")]
    public void AMidSentenceNameIsLowerCasedExceptAcronyms(string name, string expected)
        => Assert.That(EnglishWording.MidSentence(name), Is.EqualTo(expected));
}
