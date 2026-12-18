using System.Text.Json;
using Moq;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Policies;

[TestFixture]
public class ContentCheckPolicyValidatorTests
{
    private ContentCheckPolicyValidator _validator = null!;

    [SetUp]
    public void SetUp()
    {
        var check = new Mock<IContentCheck>();
        check.Setup(c => c.Alias).Returns("sample");
        check.Setup(c => c.Name).Returns("Sample check");
        check.Setup(c => c.ConfigType).Returns(typeof(SampleConfig));
        check.Setup(c => c.GetConfigSchema()).Returns(new ContentCheckConfigSchemaBuilder().BuildForType<SampleConfig>("sample"));

        _validator = PolicyValidatorFactory.Create([check.Object], [new SampleCriterion(), new OffByDefaultCriterion()]);
    }

    [Test]
    public void Validate_OwnFieldBreaksRule_NamesCheckFieldAndProblem()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 500 }"""));

        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0], Does.Contain("Sample check").And.Contain("Item limit").And.Contain("between 1 and 100"));
    }

    [Test]
    public void Validate_RequiredStringMissing_IsReported()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 5, "label": "" }"""));

        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0], Does.Contain("Label"));
    }

    [Test]
    public void Validate_EnabledCriterionSettingBreaksRule_NamesCriterionAndDottedKey()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 5, "criteria": { "sample-length": { "enabled": true, "max": 0 } } }"""));

        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(
            messages[0],
            Does.Contain("Sample check").And.Contain("Length").And.Contain("Maximum length").And.Contain("criteria.sample-length.max"));
    }

    [Test]
    public void Validate_DisabledCriterionWithBadSetting_IsIgnored()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 5, "criteria": { "sample-length": { "enabled": false, "max": 0 } } }"""));

        Assert.That(messages, Is.Empty);
    }

    [Test]
    public void Validate_CriterionOffByDefaultAndNoEnabledFlag_IsIgnored()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 5, "criteria": { "sample-off": { "max": 0 } } }"""));

        Assert.That(messages, Is.Empty);
    }

    [Test]
    public void Validate_CriterionOnByDefaultAndNoEnabledFlag_IsChecked()
    {
        var messages = _validator.Validate(Policy("""{ "limit": 5, "criteria": { "sample-length": { "max": 0 } } }"""));

        Assert.That(messages, Has.Count.EqualTo(1));
    }

    [Test]
    public void Validate_WrongValueType_ReportsShapeInsteadOfThrowing()
    {
        var messages = _validator.Validate(Policy("""{ "limit": "lots" }"""));

        Assert.That(messages, Has.Count.EqualTo(1));
        Assert.That(messages[0], Does.Contain("Sample check").And.Contain("not in the expected shape"));
    }

    [Test]
    public void Validate_ValidConfig_HasNoMessages()
        => Assert.That(_validator.Validate(Policy("""{ "limit": 5, "criteria": { "sample-length": { "enabled": true, "max": 10 } } }""")), Is.Empty);

    [Test]
    public void Validate_NoStoredConfigOrUnknownCheck_IsIgnored()
    {
        var policy = new ContentCheckPolicy
        {
            Alias = "p",
            ContentTypeKey = Guid.NewGuid(),
            Name = "P",
            Checks =
            [
                new ContentCheckPolicyCheck { CheckTypeAlias = "sample" },
                new ContentCheckPolicyCheck { CheckTypeAlias = "not-installed", Config = Config("""{ "x": 1 }""") },
            ],
        };

        Assert.That(_validator.Validate(policy), Is.Empty);
    }

    [Test]
    public void SavePolicyAsync_InvalidConfig_ThrowsAndStoresNothing()
    {
        var repository = new Mock<IContentCheckPolicyRepository>();
        var service = new ContentCheckPolicyService(repository.Object, Mock.Of<Umbraco.Cms.Core.Events.IEventAggregator>(), _validator);

        var ex = Assert.ThrowsAsync<ContentCheckPolicyValidationException>(
            async () => await service.SavePolicyAsync(Policy("""{ "limit": 500 }""")));

        Assert.That(ex!.Errors, Has.Count.EqualTo(1));
        repository.Verify(r => r.SaveAsync(It.IsAny<ContentCheckPolicy>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ContentCheckConfig Config(string json) => new() { Config = JsonDocument.Parse(json).RootElement.Clone() };

    private static ContentCheckPolicy Policy(string configJson) => new()
    {
        Alias = "p",
        ContentTypeKey = Guid.NewGuid(),
        Name = "P",
        Checks = [new ContentCheckPolicyCheck { CheckTypeAlias = "sample", Config = Config(configJson) }],
    };

    private sealed class SampleConfig
    {
        [ContentCheckField(Label = "Item limit")]
        [System.ComponentModel.DataAnnotations.Range(1, 100)]
        public int Limit { get; set; } = 10;

        [ContentCheckField(Label = "Label")]
        public string Label { get; set; } = "x";
    }

    [ContentCheckCriterion("sample", "sample-length", "Length")]
    private sealed class SampleCriterion : ContentCheckCriterionBase<object, SampleCriterion.Settings>
    {
        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(IReadOnlyList<object> items, Settings config, ContentCheckCriterionContext context) => [];

        public sealed class Settings
        {
            [ContentCheckField(Label = "Maximum length")]
            [System.ComponentModel.DataAnnotations.Range(1, 500)]
            public int Max { get; set; } = 120;
        }
    }

    [ContentCheckCriterion("sample", "sample-off", "Off", DefaultOn = false)]
    private sealed class OffByDefaultCriterion : ContentCheckCriterionBase<object, SampleCriterion.Settings>
    {
        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(IReadOnlyList<object> items, SampleCriterion.Settings config, ContentCheckCriterionContext context) => [];
    }
}
