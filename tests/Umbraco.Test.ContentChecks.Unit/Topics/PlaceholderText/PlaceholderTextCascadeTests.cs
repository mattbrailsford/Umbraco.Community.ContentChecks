using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText.PlaceholderTextTestSupport;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText;

// R12: the page reads its nested blocks; a cascaded element reads its own properties only.
public class PlaceholderTextCascadeTests
{
    private static ContentCheckElementInstance Block(string alias, params ContentCheckElementPropertyValue[] values)
        => new()
        {
            Key = Guid.NewGuid(),
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = alias,
            Values = values,
        };

    private static ContentCheckElementPropertyValue Text(string alias, string value)
        => new() { Alias = alias, PropertyEditorAlias = TextBox, Value = value };

    private static ContentCheckElementPropertyValue Blocks(string alias, string raw)
        => new() { Alias = alias, PropertyEditorAlias = BlockList, Value = raw };

    private static IContentCheckElementSource Source(ContentCheckElementInstance row, ContentCheckElementInstance inner)
        => new FakeContentCheckElementSourceByValue(BlockList, new Dictionary<object, IReadOnlyList<ContentCheckElementInstance>>
        {
            ["outer"] = [row],
            ["inner"] = [inner],
        });

    private static InMemoryContentCheckSnapshot Root()
        => Page("rows", BlockList, "outer");

    [TestFixture]
    public class GivenPlaceholderTwoBlocksDeep
    {
        private readonly ContentCheckElementInstance _inner = Block("faqItem", Text("answer", "lorem ipsum"));
        private ContentCheckElementInstance _row = null!;
        private IContentCheckElementSource _source = null!;

        [SetUp]
        public void SetUp()
        {
            _row = Block("faqRow", Text("title", "Clean"), Blocks("items", "inner"));
            _source = Source(_row, _inner);
        }

        [Test]
        public async Task PageReportsItOnceAtTheNestedBlockWithItsFullPath()
        {
            var result = await Run(Root(), null, _source);

            var target = Criterion(result, "no-placeholder").Targets.Single();
            Assert.Multiple(() =>
            {
                Assert.That(target.PropertyAlias, Is.EqualTo("answer"));
                Assert.That(target.Path!.Select(s => s.ElementKey), Is.EqualTo(new[] { _row.Key, _inner.Key }));
            });
        }

        [Test]
        public async Task CascadedOuterBlockReadsOnlyItsOwnPropertiesSoReportsNothing()
        {
            var result = await Run(new ContentCheckElementInstanceSnapshot(_row, null), null, _source);

            Assert.That(Criterion(result, "no-placeholder").Status, Is.EqualTo(ContentCheckStatus.Pass));
        }

        [Test]
        public async Task PageAndCascadedOuterBlockTogetherReportItOnce()
        {
            var page = await Run(Root(), null, _source);
            var cascaded = await Run(new ContentCheckElementInstanceSnapshot(_row, null), null, _source);

            var targets = Criterion(page, "no-placeholder").Targets
                .Concat(Criterion(cascaded, "no-placeholder").Targets)
                .ToList();
            Assert.That(targets, Has.Count.EqualTo(1));
        }
    }

    [TestFixture]
    public class GivenPlaceholderInACascadedBlocksOwnProperty
    {
        [Test]
        public async Task TheBlockReportsItWithNoPathOfItsOwn()
        {
            var block = Block("faqItem", Text("answer", "lorem ipsum"));

            var result = await Run(new ContentCheckElementInstanceSnapshot(block, null), null);

            var target = Criterion(result, "no-placeholder").Targets.Single();
            Assert.Multiple(() =>
            {
                Assert.That(target.PropertyAlias, Is.EqualTo("answer"));
                Assert.That(target.Path, Is.Null);
            });
        }
    }
}
