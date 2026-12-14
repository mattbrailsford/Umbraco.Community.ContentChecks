using NUnit.Framework;

// ReSharper disable once CheckNamespace -- deliberately no namespace, so this applies to the whole
// assembly. Umbraco.Cms.Tests.Integration's own GlobalSetupTeardown is a [SetUpFixture] in its own
// NuGet package assembly, so it never runs for this one. This delegates to it: SetUp loads the test
// configuration UmbracoTestServerTestBase reads, and TearDown removes the pooled SQLite test
// databases UmbracoIntegrationTest creates.
[SetUpFixture]
public class CustomGlobalSetupTeardown
{
    private static GlobalSetupTeardown? _setupTeardown;

    [OneTimeSetUp]
    public void SetUp()
    {
        _setupTeardown = new GlobalSetupTeardown();
        _setupTeardown.SetUp();
    }

    [OneTimeTearDown]
    public void TearDown() => _setupTeardown?.TearDown();
}
