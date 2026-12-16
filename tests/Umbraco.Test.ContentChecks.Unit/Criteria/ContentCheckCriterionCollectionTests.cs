using Moq;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.PhraseLists;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Criteria;

[TestFixture]
public class ContentCheckCriterionCollectionTests
{
    [ContentCheckCriterion("fake-topic", "fake-criterion", "Fake criterion", Group = "fakeGroup", Fixer = ContentCheckFixer.Both, DefaultOn = false)]
    private sealed class FakeCriterion : ContentCheckCriterionBase<string, FakeCriterion.Settings>
    {
        public sealed class Settings
        {
            public int Min { get; set; } = 5;
        }

        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<string> items,
            Settings config,
            ContentCheckCriterionContext context)
        {
            var status = items.Any(i => i.Length < config.Min) ? ContentCheckStatus.Fail : ContentCheckStatus.Pass;
            return
            [
                new ContentCheckCriterionResult
                {
                    Alias = Alias,
                    Name = Name,
                    Status = status,
                    Message = "m",
                },
            ];
        }
    }

    [ContentCheckCriterion("other-topic", "other", "Other")]
    private sealed class OtherCriterion : ContentCheckCriterionBase<string, object>
    {
        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<string> items, object config, ContentCheckCriterionContext context) => [];
    }

    private static ContentCheckCriterionCollection Build()
        => new(() => [new FakeCriterion(), new OtherCriterion()]);

    [Test]
    public void ResolvesFakeCriterionByTopicAlias()
    {
        var found = Build().GetByTopic("fake-topic");

        Assert.That(found, Has.Count.EqualTo(1));
        Assert.That(found[0].Alias, Is.EqualTo("fake-criterion"));
    }

    [Test]
    public void ReadsIdentityAndDefaultsFromTheAttribute()
    {
        var criterion = Build().GetByTopic("fake-topic")[0];

        Assert.Multiple(() =>
        {
            Assert.That(criterion.Name, Is.EqualTo("Fake criterion"));
            Assert.That(criterion.Group, Is.EqualTo("fakeGroup"));
            Assert.That(criterion.Fixer, Is.EqualTo(ContentCheckFixer.Both));
            Assert.That(criterion.DefaultOn, Is.False);
            Assert.That(criterion.DefaultStatus, Is.EqualTo(ContentCheckStatus.Warn));
            Assert.That(criterion.ConfigType, Is.EqualTo(typeof(FakeCriterion.Settings)));
        });
    }

    [Test]
    public void EvaluatesThroughTheNonGenericContract()
    {
        var criterion = Build().GetByTopic("fake-topic")[0];

        var results = criterion.Evaluate(
            ["ab"],
            new FakeCriterion.Settings { Min = 5 },
            new ContentCheckCriterionContext { ContentKey = Guid.NewGuid(), PhraseLists = Mock.Of<IContentCheckPhraseLists>() });

        Assert.That(results.Single().Status, Is.EqualTo(ContentCheckStatus.Fail));
    }

    [Test]
    public void UnknownTopicReturnsNothing()
        => Assert.That(Build().GetByTopic("nope"), Is.Empty);
}
