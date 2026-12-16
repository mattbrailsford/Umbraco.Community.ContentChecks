using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Events;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Markup;
using Umbraco.Community.ContentChecks.Tests.Unit.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Markup;

// S14: Fast enough to run on save
public class ContentCheckPageModelSharingTests
{
    public class HappyPath
    {
        // AC1. Given four markup topics on one policy
        // (fetch-once and parse-once are covered by ContentCheckRunnerTests; this covers the model)
        [TestFixture]
        public class GivenOneFetchPerRun
        {
            // When the item is checked
            [Test]
            public async Task PageFetchedParsedOnce()
            {
                var markupProvider = new Mock<IContentCheckMarkupProvider>();
                markupProvider
                    .Setup(p => p.GetMarkupAsync(It.IsAny<ContentCheckMarkupRequest>(), It.IsAny<CancellationToken>()))
                    .ReturnsAsync(new ContentCheckMarkupResult { Success = true, Html = "<main><h1>Hi</h1></main>" });
                var runner = new ContentCheckRunner(
                    new InMemoryContentCheckResultCache(),
                    new Mock<IEventAggregator>().Object,
                    markupProvider.Object,
                    Mock.Of<IContentCheckAttributionBuilder>());

                var seen = new System.Collections.Concurrent.ConcurrentBag<ContentCheckPageModel>();
                var checks = Enumerable.Range(0, 4).Select(i => new ResolvedContentCheck
                {
                    CheckKey = Guid.NewGuid(),
                    CheckType = new FakeMarkupContentCheck(
                        $"markup-{i}",
                        ContentCheckCost.Metered,
                        ContentCheckKind.Deterministic,
                        context =>
                        {
                            seen.Add(context.GetPageModelAsync().GetAwaiter().GetResult());
                            return new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "ok" };
                        }),
                    Config = new ContentCheckConfig(),
                    RequirementLevel = RequirementLevel.Recommended,
                }).ToList();

                await runner.RunAsync(
                    new ContentCheckRunRequest { Content = new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page"), Checks = checks },
                    CancellationToken.None);

                Assert.That(seen.Distinct().Count(), Is.EqualTo(1));
            }
        }
    }
}
