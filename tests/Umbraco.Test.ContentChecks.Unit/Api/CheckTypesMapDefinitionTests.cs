using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Mapping;
using Umbraco.Cms.Core.Scoping;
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

    private static CheckConfigFieldResponseModel Map(ContentCheckField field)
    {
        var definitions = new MapDefinitionCollection(() => [new CheckTypesMapDefinition()]);
        var mapper = new UmbracoMapper(definitions, Mock.Of<ICoreScopeProvider>(), NullLogger<UmbracoMapper>.Instance);

        return mapper.Map<ContentCheckField, CheckConfigFieldResponseModel>(field)!;
    }
}
