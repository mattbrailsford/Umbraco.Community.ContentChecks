using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

// S13: Old checks replaced
public class Wave1CheckTypesIntegrationTests
{
    private const string TopicsNamespacePrefix = "Umbraco.Community.ContentChecks.Core.Topics.";

    [TestFixture]
    [UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
    public abstract class RegisteredCollectionsTestBase : UmbracoIntegrationTest
    {
        protected override void CustomTestSetup(IUmbracoBuilder builder) => builder.AddContentChecks();

        protected override void SetUpTestConfiguration(IConfigurationBuilder configBuilder)
        {
            base.SetUpTestConfiguration(configBuilder);
            configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tests:Database:DatabaseType"] = "Sqlite",
                ["Tests:Database:PrepareThreadCount"] = "1",
                ["Tests:Database:SchemaDatabaseCount"] = "1",
                ["Tests:Database:EmptyDatabasesCount"] = "1",
            });
        }
    }

    public class HappyPath
    {
        // AC1. Given the policy check picker
        public class GivenNewTopicsListed : RegisteredCollectionsTestBase
        {
            // When it opens
            [Test]
            public void ImagesHeadingsLinksSearchAppearanceLinkTargetsPlaceholderTextListed()
            {
                var aliases = GetRequiredService<ContentCheckCollection>().Select(c => c.Alias).ToList();

                Assert.That(
                    aliases,
                    Is.SupersetOf(new[] { "images", "headings", "links", "search-appearance", "link-targets", "placeholder-text" }));
            }
        }

        // AC2. Given the policy check picker
        public class GivenOldChecksGone : RegisteredCollectionsTestBase
        {
            // When it opens
            [Test]
            public void ImageAltTextH1HeadingNotListed()
            {
                var aliases = GetRequiredService<ContentCheckCollection>().Select(c => c.Alias).ToList();

                Assert.That(aliases, Has.None.EqualTo("image-alt-text"));
                Assert.That(aliases, Has.None.EqualTo("h1-heading"));
            }
        }

        // Every concrete check and criterion under Topics is registered, and only once.
        public class GivenEveryTopicTypeRegistered : RegisteredCollectionsTestBase
        {
            [Test]
            public void EveryConcreteCheckUnderTopicsIsInTheCollectionExactlyOnce()
                => AssertRegisteredExactlyOnce(typeof(IContentCheck), GetRequiredService<ContentCheckCollection>().Select(c => c.GetType()));

            [Test]
            public void EveryConcreteCriterionUnderTopicsIsInTheCollectionExactlyOnce()
                => AssertRegisteredExactlyOnce(typeof(IContentCheckCriterion), GetRequiredService<ContentCheckCriterionCollection>().Select(c => c.GetType()));

            private static void AssertRegisteredExactlyOnce(Type contract, IEnumerable<Type> registered)
            {
                var expected = typeof(IContentCheck).Assembly.GetTypes()
                    .Where(t => t is { IsClass: true, IsAbstract: false, Namespace: not null }
                        && t.Namespace.StartsWith(TopicsNamespacePrefix, StringComparison.Ordinal)
                        && contract.IsAssignableFrom(t))
                    .ToList();

                Assert.That(expected, Is.Not.Empty);
                var registeredTypes = registered.ToList();
                foreach (var type in expected)
                {
                    Assert.That(registeredTypes.Count(r => r == type), Is.EqualTo(1), type.Name);
                }
            }
        }
    }

    public class SadPath
    {
        // AC5. Given a policy that still references `image-alt-text`
        public class GivenStoredConfigWithAnOldAlias : RegisteredCollectionsTestBase
        {
            // When the item is checked
            [Test]
            public async Task CheckSkippedUnknownAnyMissingCheckType()
            {
                var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
                var created = await GetRequiredService<IContentTypeService>().CreateAsync(pageType, Constants.Security.SuperUserKey);
                Assert.That(created.Success, Is.True);

                await GetRequiredService<IContentCheckPolicyService>().SavePolicyAsync(new ContentCheckPolicy
                {
                    Alias = "old-alias",
                    Name = "Old alias",
                    ContentTypeKey = pageType.Key,
                    Checks =
                    [
                        new ContentCheckPolicyCheck { CheckTypeAlias = "image-alt-text" },
                        new ContentCheckPolicyCheck { CheckTypeAlias = "required-property" },
                    ],
                });

                var content = ContentBuilder.CreateSimpleContent(pageType, "Home");
                GetRequiredService<IContentService>().Save(content);

                var targets = await GetRequiredService<IContentCheckResolutionService>().ResolveAsync(content);

                var aliases = targets.Single().PolicyMatches.Single().Checks.Select(c => c.CheckType.Alias).ToList();
                Assert.That(aliases, Is.EqualTo(new[] { "required-property" }));
            }
        }
    }
}
