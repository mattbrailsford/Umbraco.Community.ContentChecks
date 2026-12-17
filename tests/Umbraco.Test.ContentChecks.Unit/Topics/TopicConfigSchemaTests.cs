using System.Text.Json;
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Topics;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics;

// S2: Criteria settings in the check settings modal
public class TopicConfigSchemaTests
{
    private const string AltGroup = "#ccFieldGroups_altTextQualityLabel";
    private const string DefaultGroup = "#ccFieldGroups_criteriaLabel";

    public class HappyPath
    {
        // AC1. Given an Images check with "Length" minimum set to 20
        [TestFixture]
        public class GivenSettingsKeys
        {
            // When the check is saved
            [Test]
            public void ConfigHoldsCriteriaAltLengthMin20NestedUnderCriteria()
            {
                var schema = Build(Images());
                var config = Parse("""{"criteria":{"alt-length":{"enabled":true,"min":20}}}""");

                var (_, settings) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "alt-length"), config);

                Assert.That(schema.Fields.Select(f => f.Key), Does.Contain("criteria.alt-length.min").And.Contain("criteria.alt-length.enabled"));
                Assert.That(((AltLengthCriterion.Settings)settings).Min, Is.EqualTo(20));
            }
        }

        // AC2. Given the Configure Images modal
        [TestFixture]
        public class GivenGeneralBoxStaysStandard
        {
            // When it opens
            [Test]
            public void GeneralBoxHoldsOnlyNameRequirementLevelIfNotEvaluated()
            {
                var schema = Build(Images());

                var ungrouped = schema.Fields.Where(f => f.Group is null).Select(f => f.Key);
                Assert.That(ungrouped, Is.EqualTo(new[] { "topicSetting" }));
                Assert.That(schema.Fields.Where(f => f.Key.StartsWith("criteria.")).Select(f => f.Group), Does.Not.Contain(null));
            }
        }

        // AC3. Given a topic with criteria that have no group
        [TestFixture]
        public class GivenUngroupedCriteriaBox
        {
            // When the modal opens
            [Test]
            public void ThoseCriteriaSitBoxHeadedCcFieldGroupsCriteriaLabelCriteriaRightAfter()
            {
                var schema = Build(Images());

                var groups = schema.Fields.Where(f => f.Group is not null).Select(f => f.Group).Distinct().ToList();
                Assert.That(groups, Is.EqualTo(new[] { DefaultGroup, AltGroup }));
                Assert.That(schema.Fields.Where(f => f.Group == DefaultGroup).Select(f => f.Key), Does.Contain("criteria.has-alt-attribute.enabled"));
            }
        }

        // AC4. Given the Images topic
        [TestFixture]
        public class GivenNamedGroupBox
        {
            // When the modal opens
            [Test]
            public void BoxHeadedAltTextQualityCcFieldGroupsAltTextQualityLabelHoldsNotFile()
            {
                var schema = Build(Images());

                var toggles = schema.Fields
                    .Where(f => f.Group == AltGroup && f.Key.EndsWith(".enabled"))
                    .Select(f => f.Label);
                Assert.That(toggles, Is.EqualTo(new[] { "Not a file name", "Not placeholder text", "No image-of prefix", "Length", "Not repeated" }));
            }

            [Test]
            public void ToggleLabelIsTheCriterionNameAndDescriptionIsItsOneLine()
            {
                var toggle = Build(Images()).Fields.Single(f => f.Key == "criteria.alt-length.enabled");

                Assert.That(toggle.Label, Is.EqualTo("Length"));
                Assert.That(toggle.Description, Is.EqualTo("Alt text is a sensible length."));
            }

            [Test]
            public void EverySettingShowsOnlyWhileItsCriterionIsOn()
            {
                var fields = Build(Images()).Fields;

                var min = fields.Single(f => f.Key == "criteria.alt-length.min");
                Assert.That(min.VisibleWhen!.Key, Is.EqualTo("criteria.alt-length.enabled"));
                Assert.That(min.VisibleWhen.Values, Is.EqualTo(new object[] { true }));
                Assert.That(fields.Where(f => f.Key.EndsWith(".enabled") || !f.Key.StartsWith("criteria.")).Select(f => f.VisibleWhen), Has.All.Null);
            }

            [Test]
            public void EachCriterionToggleIsFollowedByItsOwnFields()
            {
                var keys = Build(Images()).Fields.Where(f => f.Group == AltGroup).Select(f => f.Key).ToList();

                var at = keys.IndexOf("criteria.alt-length.enabled");
                Assert.That(keys.Skip(at).Take(3), Is.EqualTo(new[] { "criteria.alt-length.enabled", "criteria.alt-length.min", "criteria.alt-length.max" }));
            }

            [Test]
            public void CriterionFieldsAreSortedInDisplayOrder()
            {
                var fields = Build(Images()).Fields.Where(f => f.Key.StartsWith("criteria.")).ToList();

                Assert.That(fields.Select(f => f.SortOrder), Is.Ordered.And.Unique);
            }
        }

        // AC6. Given a new Images check
        [TestFixture]
        public class GivenDefaults
        {
            // When the modal opens
            [Test]
            public void NotRepeatedOffEveryOtherCriterionLengthShows10150()
            {
                var fields = Build(Images()).Fields;

                Assert.That(fields.Single(f => f.Key == "criteria.alt-repeated.enabled").DefaultValue, Is.EqualTo(false));
                Assert.That(
                    fields.Where(f => f.Key.EndsWith(".enabled") && f.Key != "criteria.alt-repeated.enabled").Select(f => f.DefaultValue),
                    Has.All.EqualTo(true));
                Assert.That(fields.Single(f => f.Key == "criteria.alt-length.min").DefaultValue, Is.EqualTo(10));
                Assert.That(fields.Single(f => f.Key == "criteria.alt-length.max").DefaultValue, Is.EqualTo(150));
            }
        }

        // AC9. Given an Images check saved before "Not repeated" existed, so `criteria` has no `alt-repeated` block
        [TestFixture]
        public class GivenMissingSettingsTakeDefaults
        {
            // When the check runs
            [Test]
            public void AltRepeatedUsesDefaultOff()
            {
                var config = Parse("""{"criteria":{"alt-length":{"enabled":true}}}""");

                var (enabled, _) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "alt-repeated"), config);

                Assert.That(enabled, Is.False);
            }

            [Test]
            public void MissingFieldsInABlockTakeTheirDefaults()
            {
                var config = Parse("""{"criteria":{"alt-length":{"enabled":true,"min":20}}}""");

                var (_, settings) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "alt-length"), config);

                Assert.That(((AltLengthCriterion.Settings)settings).Max, Is.EqualTo(150));
            }

            [Test]
            public void NoConfigAtAllTakesTheDefaults()
            {
                var (enabled, settings) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "alt-length"), null);

                Assert.That(enabled, Is.True);
                Assert.That(((AltLengthCriterion.Settings)settings).Min, Is.EqualTo(10));
            }
        }

        [TestFixture]
        public class GivenAValueAtTheEndOfAPath
        {
            [Test]
            public void ItIsStoredWholeWhateverItsType()
            {
                var config = Parse("""{"criteria":{"phrases":{"enabled":true,"words":["a","b"]}}}""");

                var (_, settings) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "phrases"), config);

                Assert.That(((PhrasesCriterion.Settings)settings).Words, Is.EqualTo(new[] { "a", "b" }));
            }

            [Test]
            public void TheSchemaHasOneFieldKeyedByTheWholePath()
            {
                var fields = Build(Images()).Fields.Where(f => f.Key.StartsWith("criteria.phrases.")).ToList();

                Assert.That(fields.Select(f => f.Key), Is.EqualTo(new[] { "criteria.phrases.enabled", "criteria.phrases.words" }));
            }
        }

        [TestFixture]
        public class GivenFieldOrder
        {
            [Test]
            public void CriteriaGroupComesFirstThenNamedGroupsInFirstListedOrder()
            {
                var schema = Build(
                    new FakeCriterion("a", "Alpha", "groupB"),
                    new FakeCriterion("b", "Beta", null),
                    new FakeCriterion("c", "Gamma", "groupA"),
                    new FakeCriterion("d", "Delta", "groupB"));

                var groups = schema.Fields.Where(f => f.Group is not null).Select(f => f.Group).Distinct();
                Assert.That(groups, Is.EqualTo(new[] { DefaultGroup, "#ccFieldGroups_groupBLabel", "#ccFieldGroups_groupALabel" }));
                Assert.That(
                    schema.Fields.Where(f => f.Group == "#ccFieldGroups_groupBLabel").Select(f => f.Key),
                    Is.EqualTo(new[] { "criteria.a.enabled", "criteria.d.enabled" }));
            }
        }
    }

    public class SadPath
    {
        // AC7. Given a topic whose criteria all have a named group
        [TestFixture]
        public class GivenNoUngroupedCriteria
        {
            // When the modal opens
            [Test]
            public void ThereNoCriteriaBox()
            {
                var schema = Build(new FakeCriterion("a", "Alpha", "groupA"));

                Assert.That(schema.Fields.Select(f => f.Group), Does.Not.Contain(DefaultGroup));
            }
        }

        // AC8. Given Length switched off with minimum 20
        [TestFixture]
        public class GivenSwitchedOffCriterionKeepsItsValues
        {
            // When the check is saved and reopened
            [Test]
            public void MinimumIsHiddenWhileOffAndStillHolds20WhenSwitchedBackOn()
            {
                var config = Parse("""{"criteria":{"alt-length":{"enabled":false,"min":20}}}""");

                var (enabled, settings) = new ContentCheckConfigResolver().ResolveCriterion(Criterion(Images(), "alt-length"), config);

                Assert.That(enabled, Is.False);
                Assert.That(((AltLengthCriterion.Settings)settings).Min, Is.EqualTo(20));
                Assert.That(
                    Build(Images()).Fields.Single(f => f.Key == "criteria.alt-length.min").VisibleWhen!.Key,
                    Is.EqualTo("criteria.alt-length.enabled"));
            }
        }

        [TestFixture]
        public class GivenACriterionAliasWithADot
        {
            [Test]
            public void TheSchemaIsRefused()
            {
                var ex = Assert.Throws<InvalidOperationException>(() => Build(new FakeCriterion("alt.length", "Bad", null)));

                Assert.That(ex!.Message, Does.Contain("alt.length"));
            }
        }
    }

    private static IContentCheckCriterion[] Images() =>
    [
        new FakeCriterion("not-filename", "Not a file name", "altTextQuality"),
        new FakeCriterion("not-placeholder", "Not placeholder text", "altTextQuality"),
        new FakeCriterion("no-image-of", "No image-of prefix", "altTextQuality"),
        new AltLengthCriterion(),
        new FakeCriterion("alt-repeated", "Not repeated", "altTextQuality", defaultOn: false),
        new FakeCriterion("has-alt-attribute", "Has an alt attribute", null),
        new PhrasesCriterion(),
    ];

    private static IContentCheckCriterion Criterion(IContentCheckCriterion[] all, string alias)
        => all.Single(c => c.Alias == alias);

    private static ContentCheckConfigSchema Build(params IContentCheckCriterion[] criteria)
        => TopicConfigSchema.Build(new ContentCheckConfigSchemaBuilder(), typeof(TopicConfig), "images", criteria);

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private sealed class TopicConfig
    {
        public string TopicSetting { get; set; } = "x";
    }

    [ContentCheckCriterion("images", "alt-length", "Length", Group = "altTextQuality", Description = "Alt text is a sensible length.")]
    private sealed class AltLengthCriterion : ContentCheckCriterionBase<string, AltLengthCriterion.Settings>
    {
        public sealed class Settings
        {
            public int Min { get; set; } = 10;

            public int Max { get; set; } = 150;
        }

        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<string> items, Settings config, ContentCheckCriterionContext context) => [];
    }

    [ContentCheckCriterion("images", "phrases", "Phrases")]
    private sealed class PhrasesCriterion : ContentCheckCriterionBase<string, PhrasesCriterion.Settings>
    {
        public sealed class Settings
        {
            public string[] Words { get; set; } = [];
        }

        public override IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<string> items, Settings config, ContentCheckCriterionContext context) => [];
    }

    private sealed class FakeCriterion(string alias, string name, string? group, bool defaultOn = true) : IContentCheckCriterion
    {
        public string Alias => alias;

        public string Name => name;

        public string Description => $"{name} description";

        public string TopicAlias => "images";

        public string? Group => group;

        public ContentCheckFixer Fixer => ContentCheckFixer.Editor;

        public ContentCheckStatus DefaultStatus => ContentCheckStatus.Warn;

        public bool DefaultOn => defaultOn;

        public Type ConfigType => typeof(object);

        public Type ItemType => typeof(string);

        public IReadOnlyList<ContentCheckCriterionResult> Evaluate(
            IReadOnlyList<object> items, object config, ContentCheckCriterionContext context) => [];
    }
}
