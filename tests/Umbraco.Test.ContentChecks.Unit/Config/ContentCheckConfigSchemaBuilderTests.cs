using System.ComponentModel.DataAnnotations;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Config;

[TestFixture]
public class ContentCheckConfigSchemaBuilderTests
{
    private ContentCheckConfigSchemaBuilder _builder = null!;

    [SetUp]
    public void SetUp() => _builder = new ContentCheckConfigSchemaBuilder();

    [Test]
    public void BuildForType_ReadsExplicitLabelAndDescription()
    {
        var schema = _builder.BuildForType<RequiredPropertyCheckConfig>("required-property");

        var field = schema.Fields.Single(f => f.PropertyName == nameof(RequiredPropertyCheckConfig.PropertyAlias));
        Assert.That(field.Label, Is.EqualTo("Property alias"));
        Assert.That(field.Key, Is.EqualTo("propertyAlias"));
    }

    [Test]
    public void BuildForType_NonNullableStringProperty_InfersRequiredValidation()
    {
        var schema = _builder.BuildForType<RequiredPropertyCheckConfig>("required-property");

        var field = schema.Fields.Single(f => f.PropertyName == nameof(RequiredPropertyCheckConfig.PropertyAlias));
        Assert.That(field.ValidationRules.OfType<RequiredAttribute>(), Is.Not.Empty);
    }

    [Test]
    public void BuildForType_ReadsDefaultValueFromPropertyInitializer()
    {
        var schema = _builder.BuildForType<ConfigWithDefaultValue>("config-with-default-value");

        var field = schema.Fields.Single(f => f.PropertyName == nameof(ConfigWithDefaultValue.Threshold));
        Assert.That(field.DefaultValue, Is.EqualTo(0.7));
    }

    [Test]
    public void BuildForType_RangeAttribute_PassesMinAndMaxToTheEditor()
    {
        var schema = _builder.BuildForType<ConfigWithRange>("config-with-range");

        var field = schema.Fields.Single();
        var config = (System.Text.Json.JsonElement)field.EditorConfig!;
        Assert.That(config.ToString(), Is.EqualTo("""[{"alias":"min","value":1},{"alias":"max","value":50}]"""));
    }

    [Test]
    public void BuildForType_NoRange_LeavesEditorConfigEmpty()
    {
        var schema = _builder.BuildForType<ConfigWithDefaultValue>("config-with-default-value");

        Assert.That(schema.Fields.Single().EditorConfig, Is.Null);
    }

    private sealed class ConfigWithRange
    {
        [System.ComponentModel.DataAnnotations.Range(1, 50)]
        public int Count { get; set; } = 5;
    }

    private sealed class ConfigWithDefaultValue
    {
        public double Threshold { get; set; } = 0.7;
    }
}
