// SF6 — Know which places can be suggested
using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;
using Umbraco.Community.ContentChecks.Tests.Unit.Checks;
using Umbraco.Community.ContentChecks.Web.Summary;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// <c>CanSuggest</c> and <c>Segment</c> on each <c>CheckSummaryPlace</c>, set by the real
/// <c>ContentCheckSummaryBuilder</c> through <see cref="SummaryScenario"/>.
/// </summary>
public class CheckSummaryCanSuggestTests
{
    /// <summary>
    /// A document with one property of the given editor, failing the given checks (a normal one by
    /// default) on it.
    /// </summary>
    public abstract class FieldScenario : SummaryScenario
    {
        protected void ArrangeField(string alias, string editorAlias, params IContentCheck?[] checkTypes)
        {
            RootType(NamedContentType("Page", [NamedPropertyType(alias, alias, editorAlias)]));
            var checks = (checkTypes.Length == 0 ? [null] : checkTypes)
                .Select(t => Check(RequirementLevel.Mandatory, check: t))
                .ToArray();
            Arrange(
                [Target(Root, [], checks)],
                [.. checks.Select(c => StoredFor(c, ContentCheckStatus.Fail, propertyAlias: alias))]);
        }

        protected static IContentCheck MarkupCheck()
            => new FakeMarkupContentCheck(
                "page-html-check",
                ContentCheckCost.Free,
                ContentCheckKind.Deterministic,
                _ => throw new InvalidOperationException("The summary never runs a check."));
    }

    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    public class GivenAWriterAChatProfileAndAFailingTextboxPlace : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            ArrangeField("title", "Umbraco.TextBox");
        }

        [Test]
        public void ThatPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.True);
        }
    }

    // AC2
    [TestFixture]
    public class GivenAWriterAChatProfileAndAFailingRichTextPlace : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            ArrangeField("bodyText", "Umbraco.RichText");
        }

        [Test]
        public void ThatPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.True);
        }
    }

    // AC3
    [TestFixture]
    public class GivenAPlaceOnSegmentVip : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                StoredFor(check, ContentCheckStatus.Fail, targets: [new ContentCheckTarget { PropertyAlias = "title", Segment = "vip" }]));
        }

        [Test]
        public void ThatPlaceHasSegmentVip()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().Segment, Is.EqualTo("vip"));
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC4
    [TestFixture]
    public class GivenNoWriterIsRegistered : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            ArrangeField("title", "Umbraco.TextBox");
        }

        [Test]
        public void NoPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix.SelectMany(r => r.Places).ToList(), Is.Not.Empty.And.None.Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }
    }

    // AC4, no chat profile found
    [TestFixture]
    public class GivenAWriterWithNoChatProfile : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable(profileFound: false);
            ArrangeField("title", "Umbraco.TextBox");
        }

        [Test]
        public void NoPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix.SelectMany(r => r.Places).ToList(), Is.Not.Empty.And.None.Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }
    }

    // AC5
    [TestFixture]
    public class GivenAFailingPlaceOnAContentPicker : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            ArrangeField("related", "Umbraco.MultiNodeTreePicker");
        }

        [Test]
        public void ThatPlaceCannotBeSuggested()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.False);
        }
    }

    // AC6
    [TestFixture]
    public class GivenAWholePageResult : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            var check = Check(RequirementLevel.Mandatory);
            Arrange([Target(Root, [], check)], StoredFor(check, ContentCheckStatus.Fail, propertyAlias: null));
        }

        [Test]
        public void NoPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix, Is.Not.Empty);
            Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.None.Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }
    }

    // R4b: a field whose only open problems read the saved page's HTML gets no Suggest.
    [TestFixture]
    public class GivenAFieldWhoseOnlyProblemIsAPageHtmlOne : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            ArrangeField("bodyText", "Umbraco.RichText", MarkupCheck());
        }

        [Test]
        public void ThatPlaceCannotBeSuggested()
        {
            Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.False);
        }
    }

    // R4b: a mix still gets Suggest.
    [TestFixture]
    public class GivenAFieldWithAPageHtmlProblemAndAnotherProblem : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            ArrangeField("bodyText", "Umbraco.RichText", MarkupCheck(), null);
        }

        [Test]
        public void ThatPlaceCanBeSuggested()
        {
            Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.Some.Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }

        [Test]
        public void EveryRowOnThatFieldSaysSo()
        {
            Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.All.Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }
    }

    // R4b: the service names an invariant field whatever culture the problem ran for.
    [TestFixture]
    public class GivenAnInvariantFieldWithAPageHtmlProblemOnACultureAndAnotherProblemOnNone : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            RootType(NamedContentType("Page", [NamedPropertyType("bodyText", "bodyText", "Umbraco.RichText")]));
            var markup = Check(RequirementLevel.Mandatory, check: MarkupCheck());
            var other = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], markup, other)],
                [
                    StoredFor(markup, ContentCheckStatus.Fail, targets: [new ContentCheckTarget { PropertyAlias = "BodyText", Culture = "en-US" }]),
                    StoredFor(other, ContentCheckStatus.Fail, propertyAlias: "bodyText"),
                ]);
        }

        [Test]
        public void EveryPlaceOnThatFieldCanBeSuggested()
        {
            Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.Exactly(2).Matches<CheckSummaryPlace>(p => p.CanSuggest));
        }
    }

    // A culture-variant field needs a culture to say which value is meant: the service would answer
    // NotReCheckable for a place with none, so the summary doesn't offer it.
    [TestFixture]
    public class GivenAVariantFieldWithAPlaceThatHasACulture : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            var property = NamedPropertyType("title", "Title");
            property.SetupGet(p => p.Variations).Returns(ContentVariation.Culture);
            RootType(NamedContentType("Page", [property]));
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                [StoredFor(check, ContentCheckStatus.Fail, targets: [new ContentCheckTarget { PropertyAlias = "title", Culture = "da-DK" }])]);
        }

        [Test]
        public void ItCanBeSuggested()
            => Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.True);
    }

    [TestFixture]
    public class GivenAVariantFieldWithAPlaceThatHasNoCulture : FieldScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();
            WriterIsAvailable();
            var property = NamedPropertyType("title", "Title");
            property.SetupGet(p => p.Variations).Returns(ContentVariation.Culture);
            RootType(NamedContentType("Page", [property]));
            var check = Check(RequirementLevel.Mandatory);
            Arrange(
                [Target(Root, [], check)],
                [StoredFor(check, ContentCheckStatus.Fail, propertyAlias: "title")]);
        }

        [Test]
        public void ItCannotBeSuggested()
            => Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.False);
    }
}
