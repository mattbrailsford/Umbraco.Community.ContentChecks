// SF6 — Know which places can be suggested
using NUnit.Framework;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

/// <summary>
/// <c>CanSuggest</c> and <c>Segment</c> on each <c>CheckSummaryPlace</c>, set by the real
/// <c>ContentCheckSummaryBuilder</c> through <see cref="SummaryScenario"/>. Pending until T15.
/// </summary>
/// <remarks>
/// <c>CanSuggest</c>, <c>Segment</c> and <c>IContentCheckSuggestionWriter</c> don't exist yet, so
/// each spec keeps its act and assert as a comment and fails as pending. T15 gives
/// <see cref="SummaryScenario"/> an optional <c>Mock&lt;IContentCheckSuggestionWriter&gt;</c>
/// (<c>IsAvailableAsync</c> true when "a chat profile" is found) and a way to set a document
/// property's editor alias.
/// </remarks>
public class CheckSummaryCanSuggestTests
{
    // ---------------------------------------------------------------- Happy path

    // AC1
    [TestFixture]
    public class GivenAWriterAChatProfileAndAFailingTextboxPlace : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: an available writer; a Mandatory check failing on "title", a Umbraco.TextBox property.
        }

        [Test]
        [Ignore("Pending")]
        public void ThatPlaceCanBeSuggested()
        {
            // Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.True);
            Assert.Fail("Pending: a failing Textbox place has canSuggest true");
        }
    }

    // AC2
    [TestFixture]
    public class GivenAWriterAChatProfileAndAFailingRichTextPlace : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: an available writer; a Mandatory check failing on "bodyText", a Umbraco.RichText property.
        }

        [Test]
        [Ignore("Pending")]
        public void ThatPlaceCanBeSuggested()
        {
            // Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.True);
            Assert.Fail("Pending: a failing Rich Text place has canSuggest true");
        }
    }

    // AC3
    [TestFixture]
    public class GivenAPlaceOnSegmentVip : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: a stored failing result whose target names segment "vip".
        }

        [Test]
        [Ignore("Pending")]
        public void ThatPlaceHasSegmentVip()
        {
            // Assert.That(Summary.MustFix.Single().Places.Single().Segment, Is.EqualTo("vip"));
            Assert.Fail("Pending: a place carries its segment");
        }
    }

    // ---------------------------------------------------------------- Sad path

    // AC4
    [TestFixture]
    public class GivenNoWriterIsRegistered : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: no writer (the AI project isn't installed); failing Textbox and Rich Text places.
        }

        [Test]
        [Ignore("Pending")]
        public void NoPlaceCanBeSuggested()
        {
            // Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.None.Matches<CheckSummaryPlace>(p => p.CanSuggest));
            Assert.Fail("Pending: without a writer every place has canSuggest false");
        }
    }

    // AC5
    [TestFixture]
    public class GivenAFailingPlaceOnAContentPicker : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: an available writer; a check failing on a Umbraco.MultiNodeTreePicker property.
        }

        [Test]
        [Ignore("Pending")]
        public void ThatPlaceCannotBeSuggested()
        {
            // Assert.That(Summary.MustFix.Single().Places.Single().CanSuggest, Is.False);
            Assert.Fail("Pending: a place on an unsupported editor has canSuggest false");
        }
    }

    // AC6
    [TestFixture]
    public class GivenAWholePageResult : SummaryScenario
    {
        [SetUp]
        public void SetUp()
        {
            NewDocument();

            // T15: an available writer; a failing result with no property target (a whole-page result).
        }

        [Test]
        [Ignore("Pending")]
        public void NoPlaceCanBeSuggested()
        {
            // Assert.That(Summary.MustFix.SelectMany(r => r.Places), Has.None.Matches<CheckSummaryPlace>(p => p.CanSuggest));
            Assert.Fail("Pending: a whole-page result has no place with canSuggest true");
        }
    }
}
