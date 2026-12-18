using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckTypes.Mapping;
using Umbraco.Community.ContentChecks.Web.Api.Management.CheckTypes.Models;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Api;

// S2: Criteria settings in the check settings modal
public class CheckTypesMapDefinitionTests
{
    public class HappyPath
    {
        // AC8. Given a criterion setting linked to its criterion's On toggle
        [TestFixture]
        public class GivenAFieldWithAVisibilityCondition
        {
            // When the config schema is mapped for the Management API
            [Test]
            public void VisibleWhenCarriesTheKeyAndValues()
            {
                var model = Map(new ContentCheckField
                {
                    Key = "criteria.alt-length.min",
                    Label = "Minimum length",
                    VisibleWhen = new ContentCheckFieldCondition { Key = "criteria.alt-length.enabled", Values = [true] },
                });

                Assert.That(model.VisibleWhen!.Key, Is.EqualTo("criteria.alt-length.enabled"));
                Assert.That(model.VisibleWhen.Values, Is.EqualTo(new object[] { true }));
            }

            [Test]
            public void AFieldWithoutOneMapsToNull()
            {
                var model = Map(new ContentCheckField { Key = "name", Label = "Name" });

                Assert.That(model.VisibleWhen, Is.Null);
            }
        }
    }

    // Check types carry an icon for the policy editor's lists
    public class CheckTypeIcon
    {
        [TestFixture]
        public class GivenACheckWithAnIcon
        {
            [Test]
            public void TheResponseCarriesIt()
                => Assert.That(MapCheck("icon-wand").Icon, Is.EqualTo("icon-wand"));
        }

        [TestFixture]
        public class GivenACheckWithoutAnIcon
        {
            [Test]
            public void TheResponseCarriesTheDefaultIcon()
                => Assert.That(MapCheck(null).Icon, Is.EqualTo("icon-content-checks-clipboard-check"));
        }
    }

    private static CheckTypeResponseModel MapCheck(string? icon)
    {
        var check = new Mock<IContentCheck>();
        check.SetupGet(c => c.Icon).Returns(icon);
        check.SetupGet(c => c.Alias).Returns("a");
        check.SetupGet(c => c.Name).Returns("A");
        check.SetupGet(c => c.Description).Returns("d");

        var definitions = new MapDefinitionCollection(() => [new CheckTypesMapDefinition()]);
        var mapper = new UmbracoMapper(definitions, Mock.Of<ICoreScopeProvider>(), NullLogger<UmbracoMapper>.Instance);

        return mapper.Map<IContentCheck, CheckTypeResponseModel>(check.Object)!;
    }

    private static CheckConfigFieldResponseModel Map(ContentCheckField field)
    {
        var definitions = new MapDefinitionCollection(() => [new CheckTypesMapDefinition()]);
        var mapper = new UmbracoMapper(definitions, Mock.Of<ICoreScopeProvider>(), NullLogger<UmbracoMapper>.Instance);

        return mapper.Map<ContentCheckField, CheckConfigFieldResponseModel>(field)!;
    }
}
