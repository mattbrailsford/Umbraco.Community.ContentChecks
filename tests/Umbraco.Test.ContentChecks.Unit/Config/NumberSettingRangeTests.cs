using System.ComponentModel.DataAnnotations;
using System.Reflection;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.AI.Checks;
using Umbraco.Community.ContentChecks.Core.Config;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Config;

/// <summary>
/// Every number an editor can set on a check or criterion has a range, and the setting's default
/// sits inside it. Found by reflection, so a new number setting without a range fails here.
/// </summary>
[TestFixture]
public class NumberSettingRangeTests
{
    private static readonly Type[] _numberTypes =
        [typeof(int), typeof(long), typeof(short), typeof(double), typeof(float), typeof(decimal)];

    private static IEnumerable<PropertyInfo> NumberSettings()
    {
        var assemblies = new[] { typeof(ContentCheckFieldAttribute).Assembly, typeof(RubricContentCheckConfig).Assembly };
        return assemblies
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && !t.IsAbstract)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Where(p => p.GetCustomAttribute<ContentCheckFieldAttribute>() is not null
                && _numberTypes.Contains(Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType));
    }

    private static IEnumerable<TestCaseData> Cases()
        => NumberSettings().Select(p => new TestCaseData(p).SetName($"{p.DeclaringType!.FullName}.{p.Name}"));

    [Test]
    public void NumberSettings_AreFound()
        => Assert.That(NumberSettings().Count(), Is.GreaterThanOrEqualTo(9));

    [TestCaseSource(nameof(Cases))]
    public void NumberSetting_HasRangeContainingItsDefault(PropertyInfo property)
    {
        var range = property.GetCustomAttribute<System.ComponentModel.DataAnnotations.RangeAttribute>();
        Assert.That(range, Is.Not.Null, "has no [Range]");

        var instance = Activator.CreateInstance(property.DeclaringType!)!;
        var value = property.GetValue(instance);
        Assert.That(range!.IsValid(value), Is.True, $"default {value} is outside {range.Minimum}..{range.Maximum}");
    }
}
