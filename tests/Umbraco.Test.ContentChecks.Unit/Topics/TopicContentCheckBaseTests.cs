using System.Text.Json;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Topics;
using Umbraco.Community.ContentChecks.Tests.Unit.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics;

// S1: Topics run their criteria
public class TopicContentCheckBaseTests
{
    public class HappyPath
    {
        // AC1. Given a topic whose criteria return `Pass`, `Warn` and `Fail`
        [TestFixture]
        public class GivenWorstStatusWins
        {
            // When the topic runs
            [Test]
            public async Task TopicStatusFail()
            {
                var result = await Run(
                    [Result("a", ContentCheckStatus.Pass), Result("b", ContentCheckStatus.Warn), Result("c", ContentCheckStatus.Fail)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Fail));
            }
        }

        // AC2. Given a topic whose criteria all return `NotApplicable`
        [TestFixture]
        public class GivenNothingToLookAt
        {
            // When the topic runs
            [Test]
            public async Task TopicStatusNotApplicable()
            {
                var result = await Run([Result("a", ContentCheckStatus.NotApplicable), Result("b", ContentCheckStatus.NotApplicable)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }

        // Given a topic whose criteria all return `NotEvaluated`
        [TestFixture]
        public class GivenNothingCouldBeEvaluated
        {
            // When the topic runs
            [Test]
            public async Task TopicStatusNotEvaluated()
            {
                var result = await Run([Result("a", ContentCheckStatus.NotEvaluated), Result("b", ContentCheckStatus.NotEvaluated)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotEvaluated));
                Assert.That(result.Message, Is.EqualTo("a message"));
            }

            // When some criteria are `NotEvaluated` and the rest `Pass`
            [Test]
            public async Task MixedWithPassStatusPass()
            {
                var result = await Run([Result("a", ContentCheckStatus.NotEvaluated), Result("b", ContentCheckStatus.Pass)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Pass));
            }

            // When some criteria are `NotEvaluated` and one `Fail`s
            [Test]
            public async Task MixedWithFailStatusFail()
            {
                var result = await Run([Result("a", ContentCheckStatus.NotEvaluated), Result("b", ContentCheckStatus.Fail)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Fail));
            }

            // When some criteria are `NotEvaluated` and the rest `NotApplicable`
            [Test]
            public async Task MixedWithNotApplicableStatusNotApplicable()
            {
                var result = await Run([Result("a", ContentCheckStatus.NotEvaluated), Result("b", ContentCheckStatus.NotApplicable)]);

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
            }
        }

        // AC3. Given a criterion that finds three problem images
        [TestFixture]
        public class GivenOneResultPerCriterion
        {
            // When the topic runs
            [Test]
            public async Task CriteriaHoldsOneResultCriterionThreeTargets()
            {
                var targets = Enumerable.Range(1, 3)
                    .Select(i => new ContentCheckTarget { Element = new ContentCheckTargetElement { Locator = $"img:{i}", Snippet = "<img>" } })
                    .ToList();

                var result = await Run([Result("alt-present", ContentCheckStatus.Fail, targets: targets)]);

                Assert.That(result.Criteria, Has.Count.EqualTo(1));
                Assert.That(result.Criteria![0].Targets, Has.Count.EqualTo(3));
            }
        }

        // AC5. Given a Required property check
        [TestFixture]
        public class GivenNonTopicChecksAreUnchanged
        {
            // When it runs
            [Test]
            public async Task ResultCriteriaNull()
            {
                var check = new RequiredPropertyCheck(new FakeContentCheckInfrastructure());
                var config = new ContentCheckConfig
                {
                    Config = JsonSerializer.SerializeToElement(
                        new RequiredPropertyCheckConfig { PropertyAlias = "metaDescription" },
                        JsonSerializerOptions.Web),
                };
                var snapshot = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page")
                    .SetValue("metaDescription", string.Empty);

                var result = await check.EvaluateAsync(
                    new ContentCheckContext { Content = snapshot }, config, CancellationToken.None);

                Assert.That(result.Criteria, Is.Null);
            }
        }
    }

    public class SadPath
    {
        // AC6. Given a criterion whose "On" setting is false
        [TestFixture]
        public class GivenSwitchedOffCriterion
        {
            // When the topic runs
            [Test]
            public async Task CriterionReturnsNoResult()
            {
                var criteria = new[] { Result("a", ContentCheckStatus.Fail), Result("b", ContentCheckStatus.Pass) };

                var result = await Run(criteria, configJson: """{"criteria":{"a":{"enabled":false}}}""");

                Assert.That(result.Criteria!.Select(c => c.Alias), Is.EqualTo(new[] { "b" }));
                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC7. Given a topic with every criterion switched off
        [TestFixture]
        public class GivenAllCriteriaOff
        {
            // When the topic runs
            [Test]
            public async Task TopicStatusNotApplicable()
            {
                var result = await Run(
                    [Result("a", ContentCheckStatus.Fail), Result("b", ContentCheckStatus.Fail)],
                    configJson: """{"criteria":{"a":{"enabled":false},"b":{"enabled":false}}}""");

                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.NotApplicable));
                Assert.That(result.Criteria, Is.Empty);
            }
        }

        // AC8. Given a criterion result whose fixer resolves to `Template`
        [TestFixture]
        public class GivenTemplateResultDropped
        {
            // When the topic runs
            [Test]
            public async Task ResultNotCriteriaDoesNotChangeStatus()
            {
                var result = await Run(
                    [Result("a", ContentCheckStatus.Pass), Result("b", ContentCheckStatus.Fail, fixer: ContentCheckFixer.Template)]);

                Assert.That(result.Criteria!.Select(c => c.Alias), Is.EqualTo(new[] { "a" }));
                Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Pass));
            }
        }

        // AC9. Given two criterion results whose fixer resolves to `Template` for one content item
        [TestFixture]
        public class GivenTemplateResultLogged
        {
            // When the topic runs
            [Test]
            public async Task OneInformationLogEntryListsBothTopicCriterionElementLocator()
            {
                var key = Guid.NewGuid();
                var logger = new CapturingLogger();

                await Run(
                    [
                        Result("a", ContentCheckStatus.Fail, fixer: ContentCheckFixer.Template, targets: [Target("nav a.logo")]),
                        Result("b", ContentCheckStatus.Warn, fixer: ContentCheckFixer.Template, targets: [Target("footer img")]),
                    ],
                    logger: logger,
                    key: key,
                    culture: "da-DK");

                Assert.That(logger.Entries, Has.Count.EqualTo(1));
                var (level, message) = logger.Entries[0];
                Assert.That(level, Is.EqualTo(LogLevel.Information));
                Assert.That(message, Does.Contain("fake-topic").And.Contain("a nav a.logo").And.Contain("b footer img")
                    .And.Contain(key.ToString()).And.Contain("da-DK"));
            }
        }
    }

    [ContentCheck("fake-topic", "Fake topic")]
    private sealed class FakeTopicCheck(
        IContentCheckInfrastructure infrastructure,
        ContentCheckCriterionCollection criteria,
        ILogger logger,
        Action onCollect)
        : PropertyTopicContentCheckBase<string, object>(infrastructure, criteria, Mock.Of<IContentCheckPhraseLists>(), logger)
    {
        public override string Description => "Fake";

        protected override Task<IReadOnlyList<string>> CollectItemsAsync(
            ContentCheckContext context, object config, CancellationToken cancellationToken)
        {
            onCollect();
            return Task.FromResult<IReadOnlyList<string>>(["x"]);
        }
    }

    [ContentCheckCriterion("fake-topic", "min-length", "Min length")]
    private sealed class MinLengthCriterion : ContentCheckCriterionBase<string, MinLengthCriterion.Settings>
    {
        public sealed class Settings
        {
            public int Min { get; set; } = 1;
        }

        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<string> items, Settings config, ContentCheckCriterionContext context)
            =>
            [
                new ContentCheckCriterionResult
                {
                    Alias = Alias,
                    Name = Name,
                    Status = items.Any(i => i.Length < config.Min) ? ContentCheckStatus.Fail : ContentCheckStatus.Pass,
                    Message = "m",
                },
            ];
    }

    [TestFixture]
    public class GivenDeclaredFixer
    {
        [Test]
        public async Task ResultWithNoFixerTakesTheCriterionsDeclaredFixer()
        {
            var result = await RunDeclared(ContentCheckFixer.Both, Result("a", ContentCheckStatus.Fail));

            Assert.That(result.Criteria![0].Fixer, Is.EqualTo(ContentCheckFixer.Both));
        }

        [Test]
        public async Task ResultThatSetsItsOwnFixerKeepsIt()
        {
            var result = await RunDeclared(ContentCheckFixer.Editor, Result("a", ContentCheckStatus.Fail, fixer: ContentCheckFixer.Both));

            Assert.That(result.Criteria![0].Fixer, Is.EqualTo(ContentCheckFixer.Both));
        }

        [Test]
        public async Task ResultWithNoFixerOnATemplateCriterionIsLeftOut()
        {
            var result = await RunDeclared(ContentCheckFixer.Template, Result("a", ContentCheckStatus.Fail));

            Assert.That(result.Criteria, Is.Empty);
        }

        [Test]
        public async Task ResultThatSetsTemplateIsLeftOutWhateverTheCriterionDeclares()
        {
            var result = await RunDeclared(ContentCheckFixer.Both, Result("a", ContentCheckStatus.Fail, fixer: ContentCheckFixer.Template));

            Assert.That(result.Criteria, Is.Empty);
        }
    }

    [TestFixture]
    public class GivenCriterionSettings
    {
        [Test]
        public async Task BindsTheCriteriaBlockToTheCriterionsOwnSettings()
        {
            var collection = new ContentCheckCriterionCollection(() => [new MinLengthCriterion()]);
            var check = new FakeTopicCheck(new FakeContentCheckInfrastructure(), collection, new CapturingLogger(), () => { });
            var config = new ContentCheckConfig
            {
                Config = JsonDocument.Parse("""{"criteria":{"min-length":{"enabled":true,"min":5}}}""").RootElement.Clone(),
            };

            var result = await check.EvaluateAsync(
                new ContentCheckContext { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page") },
                config,
                CancellationToken.None);

            Assert.That(result.Status, Is.EqualTo(ContentCheckStatus.Fail));
        }

        [Test]
        public async Task CollectsItemsOnceAcrossCriteria()
        {
            var calls = 0;
            var collection = new ContentCheckCriterionCollection(
                () => [new StubCriterion(Result("a", ContentCheckStatus.Pass)), new StubCriterion(Result("b", ContentCheckStatus.Pass))]);
            var check = new FakeTopicCheck(new FakeContentCheckInfrastructure(), collection, new CapturingLogger(), () => calls++);

            await check.EvaluateAsync(
                new ContentCheckContext { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page") },
                new ContentCheckConfig(),
                CancellationToken.None);

            Assert.That(calls, Is.EqualTo(1));
        }
    }

    // The attribute is read per class, so each alias gets a tiny subclass-free wrapper instead.
    private sealed class StubCriterion(ContentCheckCriterionResult result, ContentCheckFixer declaredFixer = ContentCheckFixer.Editor) : IContentCheckCriterion
    {
        public string Alias => result.Alias;

        public string Name => result.Name;

        public string TopicAlias => "fake-topic";

        public string? Group => null;

        public string Description => "Stub";

        public ContentCheckFixer Fixer => declaredFixer;

        public ContentCheckStatus DefaultStatus => ContentCheckStatus.Warn;

        public bool DefaultOn => true;

        public Type ConfigType => typeof(object);

        public Type ItemType => typeof(string);

        public IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<object> items, object config, ContentCheckCriterionContext context) => [result];
    }

    private static ContentCheckCriterionResult Result(
        string alias,
        ContentCheckStatus status,
        ContentCheckFixer? fixer = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => new()
        {
            Alias = alias,
            Name = alias,
            Status = status,
            Message = $"{alias} message",
            Fixer = fixer,
            Targets = targets ?? [],
        };

    private static ContentCheckTarget Target(string locator)
        => new() { Element = new ContentCheckTargetElement { Locator = locator, Snippet = "<x>" } };

    private static async Task<ContentCheckResult> RunDeclared(ContentCheckFixer declared, ContentCheckCriterionResult result)
    {
        var collection = new ContentCheckCriterionCollection(() => [new StubCriterion(result, declared)]);
        var check = new FakeTopicCheck(new FakeContentCheckInfrastructure(), collection, new CapturingLogger(), () => { });

        return await check.EvaluateAsync(
            new ContentCheckContext { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page") },
            new ContentCheckConfig(),
            CancellationToken.None);
    }

    private static async Task<ContentCheckResult> Run(
        ContentCheckCriterionResult[] results,
        string? configJson = null,
        CapturingLogger? logger = null,
        Guid? key = null,
        string? culture = null)
    {
        var collection = new ContentCheckCriterionCollection(() => results.Select(r => (IContentCheckCriterion)new StubCriterion(r)));
        var check = new FakeTopicCheck(new FakeContentCheckInfrastructure(), collection, logger ?? new CapturingLogger(), () => { });
        var config = new ContentCheckConfig
        {
            Config = configJson is null ? null : JsonDocument.Parse(configJson).RootElement.Clone(),
        };
        var snapshot = new InMemoryContentCheckSnapshot(key ?? Guid.NewGuid(), "page");

        return await check.EvaluateAsync(
            new ContentCheckContext { Content = snapshot, Culture = culture }, config, CancellationToken.None);
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    private sealed class FakeContentCheckInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
