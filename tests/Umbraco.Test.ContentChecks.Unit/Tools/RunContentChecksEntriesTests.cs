#pragma warning disable UMBRACOAI_DECISION // Decision capability is experimental.
using System.Text.Json;
using Moq;
using NUnit.Framework;
using Umbraco.AI.Core.Decision;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.AI.Checks;
using Umbraco.Community.ContentChecks.AI.Tools;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Checks.Examples;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Markup.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Tests.Unit.Summary;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Tools;

[TestFixture]
public class RunContentChecksEntriesTests
{
    private static ContentCheckAggregateReport Report(params ContentCheckAggregateReportEntry[] entries) =>
        new() { ContentKey = Guid.NewGuid(), Entries = entries };

    private static ContentCheckAggregateReportEntry Entry(
        ContentCheckStatus status,
        RequirementLevel level = RequirementLevel.Mandatory,
        IReadOnlyList<ContentCheckLocationStep>? path = null,
        IReadOnlyList<ContentCheckTarget>? targets = null,
        ContentCheckNotEvaluatedReason? reason = null,
        Guid? checkKey = null) =>
        new()
        {
            Path = path ?? [],
            Entry = new ContentCheckReportEntry
            {
                CheckTypeAlias = "required-property",
                CheckKey = checkKey ?? Guid.NewGuid(),
                RequirementLevel = level,
                Result = new ContentCheckResult
                {
                    Status = status,
                    Message = "technical",
                    Instruction = "Add a title",
                    Guidance = "the rubric",
                    NotEvaluatedReason = reason,
                    Targets = targets,
                },
            },
        };

    private static async Task<List<RunContentChecksEntry>> MapAsync(
        ContentCheckAggregateReport report, Mock<IContentType>? rootType = null, string? culture = null, string? segment = null)
    {
        var content = SummaryTestData.Content(report.ContentKey);
        var contentTypeService = new Mock<IContentTypeService>();
        if (rootType is not null)
        {
            contentTypeService.Setup(s => s.GetAsync(content.Object.ContentType.Key)).ReturnsAsync(rootType.Object);
        }

        var names = await ContentCheckLocationNames.CreateAsync(
            contentTypeService.Object,
            new Mock<IDataTypeService>().Object,
            new ContentCheckElementSourceCollection(() => []),
            content.Object);
        return await RunContentChecksEntries.MapAsync(report, (_, alias) => $"name of {alias}", names, culture, segment);
    }

    [Test]
    public async Task Entry_Carries_The_Plain_Fields()
    {
        var checkKey = Guid.NewGuid();
        var report = Report(Entry(
            ContentCheckStatus.NotEvaluated,
            reason: ContentCheckNotEvaluatedReason.ShortCircuited,
            checkKey: checkKey,
            targets: [new ContentCheckTarget { PropertyAlias = "title", Culture = "da-DK", Segment = "mobile" }]));

        var entry = (await MapAsync(report)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.CheckKey, Is.EqualTo(checkKey));
            Assert.That(entry.CheckName, Is.EqualTo("name of required-property"));
            Assert.That(entry.Instruction, Is.EqualTo("Add a title"));
            Assert.That(entry.Guidance, Is.EqualTo("the rubric"));
            Assert.That(entry.NotEvaluatedReason, Is.EqualTo("ShortCircuited"));
            Assert.That(entry.Culture, Is.EqualTo("da-DK"));
            Assert.That(entry.Segment, Is.EqualTo("mobile"));
        });
    }

    [Test]
    public async Task Where_Holds_The_Tab_And_Field_Names_An_Editor_Sees()
    {
        var title = SummaryTestData.NamedPropertyType("title", "Page title");
        var rootType = SummaryTestData.NamedContentType("Page", [title], ("content", "Content", ["title"]));
        var report = Report(Entry(ContentCheckStatus.Fail, targets: [new ContentCheckTarget { PropertyAlias = "title" }]));

        var entry = (await MapAsync(report, rootType)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Where, Is.EqualTo(new[] { "Content", "Page title" }));
            Assert.That(entry.Path!.Select(p => p.Alias), Is.EqualTo(new[] { "title" }), "the path keeps the alias");
        });
    }

    [Test]
    public async Task Skipped_And_Broken_Differ()
    {
        var report = Report(
            Entry(ContentCheckStatus.NotEvaluated, reason: ContentCheckNotEvaluatedReason.ShortCircuited),
            Entry(ContentCheckStatus.NotEvaluated, reason: ContentCheckNotEvaluatedReason.Error));

        Assert.That((await MapAsync(report)).Select(e => e.NotEvaluatedReason), Is.EqualTo(new[] { "ShortCircuited", "Error" }));
    }

    [Test]
    public async Task Root_Property_Path_Is_One_Alias()
    {
        var report = Report(Entry(ContentCheckStatus.Fail, targets: [new ContentCheckTarget { PropertyAlias = "title" }]));

        var entry = (await MapAsync(report)).Single();

        Assert.That(JsonSerializer.Serialize(entry.Path), Is.EqualTo("""[{"alias":"title"}]"""));
    }

    [Test]
    public async Task Block_Property_Path_Alternates_Alias_And_Block_Key()
    {
        var rowKey = Guid.NewGuid();
        var innerKey = Guid.NewGuid();
        var report = Report(Entry(
            ContentCheckStatus.Fail,
            path: [SummaryTestData.Step("contentRows", elementKey: rowKey), SummaryTestData.Step("items", elementKey: innerKey)],
            targets: [new ContentCheckTarget { PropertyAlias = "answer" }]));

        var entry = (await MapAsync(report)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(
                JsonSerializer.Serialize(entry.Path),
                Is.EqualTo($$"""[{"alias":"contentRows"},{"blockKey":"{{rowKey}}"},{"alias":"items"},{"blockKey":"{{innerKey}}"},{"alias":"answer"}]"""));
            Assert.That(entry.BlockKey, Is.EqualTo(innerKey));
            Assert.That(entry.Where, Is.EqualTo(new[] { "contentRows", "Block", "items", "Block" }), "block names, not keys");
        });
    }

    [Test]
    public async Task Whole_Page_Result_Has_No_Path_And_Takes_The_Runs_Culture()
    {
        var report = Report(Entry(ContentCheckStatus.Fail));

        var entry = (await MapAsync(report, culture: "en-US", segment: "s")).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Path, Is.Null);
            Assert.That(entry.BlockKey, Is.Null);
            Assert.That(entry.Culture, Is.EqualTo("en-US"));
            Assert.That(entry.Segment, Is.EqualTo("s"));
        });
    }

    [Test]
    public async Task Block_Result_With_No_Property_Has_No_Path_But_Names_The_Block()
    {
        var blockKey = Guid.NewGuid();
        var report = Report(Entry(ContentCheckStatus.Fail, path: [SummaryTestData.Step("rows", elementKey: blockKey)]));
        var rootType = SummaryTestData.NamedContentType(
            "Page", [SummaryTestData.NamedPropertyType("rows", "Rows")], ("content", "Content", ["rows"]));

        var entry = (await MapAsync(report, rootType)).Single();

        Assert.Multiple(() =>
        {
            Assert.That(entry.Path, Is.Null, "a path must end with an alias");
            Assert.That(entry.BlockKey, Is.EqualTo(blockKey));
            Assert.That(entry.Where, Is.EqualTo(new[] { "Content", "Rows", "Block" }), "names the block's tab, property and label");
        });
    }

    [Test]
    public async Task Whole_Page_Result_Says_Whole_Page_In_Where()
    {
        var entry = (await MapAsync(Report(Entry(ContentCheckStatus.Fail)))).Single();

        Assert.That(entry.Where, Is.EqualTo(new[] { "Whole page" }));
    }

    [Test]
    public async Task Result_Naming_Two_Properties_Gives_One_Entry_Each()
    {
        var report = Report(Entry(
            ContentCheckStatus.Fail,
            targets: [new ContentCheckTarget { PropertyAlias = "a" }, new ContentCheckTarget { PropertyAlias = "b" }]));

        var entries = await MapAsync(report);

        Assert.That(entries.Select(e => e.Where.Single()), Is.EqualTo(new[] { "a", "b" }), "no content type is known, so names fall back to aliases");
    }

    [Test]
    public void Counts_Follow_The_Summarys_Rule()
    {
        var report = Report(
            Entry(ContentCheckStatus.Fail, RequirementLevel.Mandatory),
            Entry(ContentCheckStatus.Fail, RequirementLevel.Recommended),
            Entry(ContentCheckStatus.Warn, RequirementLevel.Mandatory),
            Entry(ContentCheckStatus.Pass, RequirementLevel.Mandatory),
            Entry(ContentCheckStatus.NotEvaluated, RequirementLevel.Mandatory));

        var (mustFix, suggestions) = RunContentChecksEntries.Count(report);

        Assert.Multiple(() =>
        {
            Assert.That(mustFix, Is.EqualTo(1));
            Assert.That(suggestions, Is.EqualTo(2));
        });
    }

    [Test]
    public void List_Tool_Reads_The_Instruction_From_Config()
    {
        var config = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias = "x", instruction = "Rewrite it" }) };
        var none = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { instruction = "  " }) };

        Assert.Multiple(() =>
        {
            Assert.That(ListContentCheckPoliciesTool.ReadInstruction(config), Is.EqualTo("Rewrite it"));
            Assert.That(ListContentCheckPoliciesTool.ReadInstruction(none), Is.Null);
            Assert.That(ListContentCheckPoliciesTool.ReadInstruction(new ContentCheckConfig()), Is.Null);
        });
    }

    [Test]
    public void List_Tool_Shows_The_Configured_Instruction_Over_The_Checks_Default()
    {
        var set = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { instruction = "Rewrite it" }) };

        Assert.That(ListContentCheckPoliciesTool.InstructionFor(Check<RequiredPropertyCheck>(), set), Is.EqualTo("Rewrite it"));
    }

    [Test]
    public void List_Tool_Shows_Each_Checks_Own_Default_Instruction()
    {
        var rubric = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { rubric = "Be kind" }) };
        var required = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias = "metaDescription" }) };
        var none = new ContentCheckConfig();

        Assert.Multiple(() =>
        {
            Assert.That(ListContentCheckPoliciesTool.InstructionFor(Check<RubricContentCheck>(), rubric), Is.EqualTo("Rewrite this to meet the rubric below."));
            Assert.That(ListContentCheckPoliciesTool.InstructionFor(Check<RequiredPropertyCheck>(), required), Is.EqualTo("Add a meta description"));
            Assert.That(ListContentCheckPoliciesTool.InstructionFor(Check<H1HeadingCheck>(), none), Is.EqualTo("Add one main heading to the page"));
            Assert.That(ListContentCheckPoliciesTool.InstructionFor(Check<ImageAltTextCheck>(), none), Is.EqualTo("Give each image a description for people who can't see it"));
        });
    }

    [Test]
    public void List_Tool_Shows_No_Instruction_For_An_Unregistered_Check()
        => Assert.That(ListContentCheckPoliciesTool.InstructionFor(null, new ContentCheckConfig()), Is.Null);

    [Test]
    public void List_Tool_Names_A_Required_Property_By_Its_Display_Name_On_The_Content_Type()
    {
        var required = new ContentCheckConfig { Config = JsonSerializer.SerializeToElement(new { propertyAlias = "seoTitle" }) };
        var propertyType = new Mock<IPropertyType>();
        propertyType.SetupGet(p => p.Alias).Returns("seoTitle");
        propertyType.SetupGet(p => p.Name).Returns("SEO Title");
        var contentType = new Mock<IContentTypeComposition>();
        contentType.SetupGet(c => c.CompositionPropertyTypes).Returns([propertyType.Object]);

        var listed = ListContentCheckPoliciesTool.InstructionFor(
            Check<RequiredPropertyCheck>(), required, ListContentCheckPoliciesTool.PropertyNamesOf(contentType.Object));
        var unknownType = ListContentCheckPoliciesTool.InstructionFor(
            Check<RequiredPropertyCheck>(), required, ListContentCheckPoliciesTool.PropertyNamesOf(null));

        Assert.Multiple(() =>
        {
            Assert.That(listed, Is.EqualTo("Add an SEO title"));
            Assert.That(unknownType, Is.EqualTo("Add a seo title"));
        });
    }

    private static IContentCheck Check<T>()
        where T : IContentCheck
    {
        var infrastructure = new ContentCheckInfrastructure(new ContentCheckConfigSchemaBuilder(), new ContentCheckConfigResolver());
        return typeof(T) == typeof(RubricContentCheck)
            ? new RubricContentCheck(Mock.Of<IAIDecisionService>(), infrastructure)
            : (IContentCheck)Activator.CreateInstance(typeof(T), infrastructure)!;
    }
}
