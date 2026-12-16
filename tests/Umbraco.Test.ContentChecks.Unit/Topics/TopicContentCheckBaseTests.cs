using System.Text.Json;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Tests.Unit.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics;

// S1: Topics run their criteria
public class TopicContentCheckBaseTests
{
    public class HappyPath
    {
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

    private sealed class FakeContentCheckInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
