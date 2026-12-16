using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Checks;

// S13: Old checks replaced
public class Wave1CheckTypesIntegrationTests
{
    public class SadPath
    {
        // AC5. Given a policy that still references `image-alt-text`
        [TestFixture]
        [UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
        public class GivenStoredConfigWithAnOldAlias : UmbracoIntegrationTest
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
