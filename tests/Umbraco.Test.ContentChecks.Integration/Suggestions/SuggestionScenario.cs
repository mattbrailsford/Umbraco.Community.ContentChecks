using System.Text.Json;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Tests.Common.Builders;
using Umbraco.Cms.Tests.Common.Testing;
using Umbraco.Cms.Tests.Integration.Testing;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Extensions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// A booted test site with the package's Core registered, for the suggestion specs that go through
/// the DI-resolved <c>IContentCheckSuggestionService</c> and <c>IContentCheckResolutionService</c>.
/// </summary>
/// <remarks>
/// Core registers no suggestion writer. Specs that need one register a scripted fake
/// <c>IContentCheckSuggestionWriter</c> in <see cref="CustomTestSetup"/> once T4 adds the seam.
/// </remarks>
[TestFixture]
[UmbracoTest(Database = UmbracoTestOptions.Database.NewSchemaPerTest)]
public abstract class SuggestionScenario : UmbracoIntegrationTest
{
    protected IContentTypeService ContentTypeService => GetRequiredService<IContentTypeService>();

    protected IContentService ContentService => GetRequiredService<IContentService>();

    protected IContentCheckPolicyService PolicyService => GetRequiredService<IContentCheckPolicyService>();

    protected IContentCheckEvaluationService EvaluationService => GetRequiredService<IContentCheckEvaluationService>();

    /// <summary>The saved page the scenario arranged.</summary>
    protected IContent Page { get; private set; } = null!;

    protected override void CustomTestSetup(IUmbracoBuilder builder) => builder.AddContentChecks();

    // Umbraco.Cms.Tests.Integration's own GlobalSetupTeardown doesn't run for this assembly, so the
    // SQLite test database settings are given here, as in the package's other integration tests.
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

    /// <summary>
    /// A saved "Home" page of the simple test page type (Textbox <c>title</c>, Rich Text
    /// <c>bodyText</c>, Textbox <c>author</c>), with one policy holding the given checks.
    /// </summary>
    protected async Task CreatePageAsync(string? title, params ContentCheckPolicyCheck[] checks)
    {
        var pageType = ContentTypeBuilder.CreateSimpleContentType("page", "Page");
        var created = await ContentTypeService.CreateAsync(pageType, Constants.Security.SuperUserKey);
        Assert.That(created.Success, Is.True, "Setup failed: the page type wasn't created.");

        await PolicyService.SavePolicyAsync(new ContentCheckPolicy
        {
            Alias = "suggestion-policy",
            Name = "Suggestion policy",
            ContentTypeKey = pageType.Key,
            Checks = checks,
        });

        var content = ContentBuilder.CreateSimpleContent(pageType, "Home");
        content.SetValue("title", title);
        ContentService.Save(content);
        Page = content;
    }

    /// <summary>A required-property check on <paramref name="propertyAlias"/> at the given level.</summary>
    protected static ContentCheckPolicyCheck RequiredProperty(string propertyAlias, RequirementLevel level = RequirementLevel.Mandatory)
        => new()
        {
            CheckTypeAlias = "required-property",
            Config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias }) },
            RequirementLevel = level,
        };
}
