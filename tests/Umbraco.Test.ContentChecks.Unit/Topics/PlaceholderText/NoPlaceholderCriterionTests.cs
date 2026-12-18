using Moq;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText;

// S11: Leftover placeholder text, a language with no phrase list
public class NoPlaceholderCriterionTests
{
    [TestFixture]
    public class GivenAnEmptyPhraseList
    {
        [Test]
        public void ThereIsNothingToLookForAndTheResultSaysSo()
        {
            var phraseLists = new Mock<IContentCheckPhraseLists>();
            phraseLists.Setup(p => p.Get("placeholderText", "sv-SE")).Returns(new HashSet<string>());
            var item = new TextItem(new ContentCheckFieldValue { Alias = "title" }, "Lorem ipsum", "sv-SE", null);

            var results = new NoPlaceholderCriterion().Evaluate(
                [item],
                new object(),
                new ContentCheckCriterionContext { ContentKey = Guid.NewGuid(), Culture = "sv-SE", PhraseLists = phraseLists.Object });

            var result = results.Single();
            Assert.Multiple(() =>
            {
                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                Assert.That(result.Message, Is.EqualTo("There are no placeholder phrases to look for in this language."));
            });
        }
    }

    [TestFixture]
    public class GivenTextWithPlaceholderWords
    {
        [Test]
        public void TheTargetQuotesTheWordsFoundOnwards()
        {
            var phraseLists = new Mock<IContentCheckPhraseLists>();
            phraseLists.Setup(p => p.Get("placeholderText", "en-US")).Returns(new HashSet<string> { "lorem ipsum" });
            var item = new TextItem(new ContentCheckFieldValue { Alias = "intro" }, "Welcome.\nLorem  ipsum dolor sit amet", "en-US", null);

            var results = new NoPlaceholderCriterion().Evaluate(
                [item],
                new object(),
                new ContentCheckCriterionContext { ContentKey = Guid.NewGuid(), Culture = "en-US", PhraseLists = phraseLists.Object });

            Assert.That(results.Single().Targets.Single().Quote, Is.EqualTo("“Lorem ipsum dolor sit amet”"));
        }
    }
}
