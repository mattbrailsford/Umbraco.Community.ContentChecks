using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

public class ContentCheckIconTests
{
    [TestFixture]
    public class GivenAnAttributeWithAnIcon
    {
        [Test]
        public void TheCheckExposesTheIcon()
        {
            IContentCheck check = new IconCheck(new FakeContentCheckInfrastructure());

            Assert.That(check.Icon, Is.EqualTo("icon-wand"));
        }
    }

    [TestFixture]
    public class GivenAnAttributeWithoutAnIcon
    {
        [Test]
        public void TheCheckExposesNoIcon()
        {
            IContentCheck check = new NoIconCheck(new FakeContentCheckInfrastructure());

            Assert.That(check.Icon, Is.Null);
        }
    }

    [TestFixture]
    public class GivenACheckImplementedBeforeIconsExisted
    {
        [Test]
        public void ItExposesNoIcon()
        {
            IContentCheck check = new LegacyCheck();

            Assert.That(check.Icon, Is.Null);
        }
    }

    [ContentCheck("with-icon", "With icon", Icon = "icon-wand")]
    private sealed class IconCheck(IContentCheckInfrastructure infrastructure)
        : MarkupContentCheckBase<EmptyConfig>(infrastructure)
    {
        public override string Description => string.Empty;

        protected override Task<ContentCheckResult> EvaluateAsync(
            ContentCheckMarkupContext context, EmptyConfig config, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    [ContentCheck("no-icon", "No icon")]
    private sealed class NoIconCheck(IContentCheckInfrastructure infrastructure)
        : MarkupContentCheckBase<EmptyConfig>(infrastructure)
    {
        public override string Description => string.Empty;

        protected override Task<ContentCheckResult> EvaluateAsync(
            ContentCheckMarkupContext context, EmptyConfig config, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    // Does not declare Icon: stands in for an implementer compiled before the member was added.
    private sealed class LegacyCheck : IContentCheck
    {
        public string Alias => "legacy";

        public string Name => "Legacy";

        public string Description => string.Empty;

        public ContentCheckCost Cost => ContentCheckCost.Free;

        public ContentCheckKind Kind => ContentCheckKind.Deterministic;

        public Type? ConfigType => null;

        public ContentCheckConfigSchema? GetConfigSchema() => null;
    }

    private sealed class EmptyConfig
    {
    }

    private sealed class FakeContentCheckInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
