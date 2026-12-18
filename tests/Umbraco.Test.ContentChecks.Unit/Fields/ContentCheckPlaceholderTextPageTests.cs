using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText.PlaceholderTextTestSupport;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Fields;

// S5: Property topics read the page and its blocks
public class ContentCheckPlaceholderTextPageTests
{
    public class HappyPath
    {
        // AC1. Given a page with placeholder text in `contentRows > faqRow > items > faqItem.answer`
        [TestFixture]
        public class GivenNestedBlocksOnThePage
        {
            // When Leftover placeholder text runs on the page
            [Test]
            public async Task ResultTargetHasPropertyAliasAnswerFullBlockPath()
            {
                var item = new ContentCheckElementInstance
                {
                    Key = Guid.NewGuid(),
                    ContentTypeKey = Guid.NewGuid(),
                    ContentTypeAlias = "faqItem",
                    Values = [new ContentCheckElementPropertyValue { Alias = "answer", PropertyEditorAlias = TextArea, Value = "Lorem ipsum" }],
                };
                var row = new ContentCheckElementInstance
                {
                    Key = Guid.NewGuid(),
                    ContentTypeKey = Guid.NewGuid(),
                    ContentTypeAlias = "faqRow",
                    Values = [new ContentCheckElementPropertyValue { Alias = "items", PropertyEditorAlias = BlockList, Value = "inner" }],
                };
                var source = new FakeContentCheckElementSourceByValue(BlockList, new Dictionary<object, IReadOnlyList<ContentCheckElementInstance>>
                {
                    ["outer"] = [row],
                    ["inner"] = [item],
                });

                var result = await Run(Page("contentRows", BlockList, "outer"), sources: source);

                var target = Criterion(result, "no-placeholder").Targets.Single();
                Assert.Multiple(() =>
                {
                    Assert.That(target.PropertyAlias, Is.EqualTo("answer"));
                    Assert.That(
                        target.Path!.Select(p => (p.PropertyAlias, p.ElementKey)),
                        Is.EqualTo(new[] { ("contentRows", row.Key), ("items", item.Key) }));
                });
            }
        }
    }
}
