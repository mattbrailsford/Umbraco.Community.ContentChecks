// S12: Criterion results in the Checks view
using NUnit.Framework;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using static Umbraco.Community.ContentChecks.Tests.Unit.Summary.SummaryTestData;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Summary;

public class CriterionSummaryRowsTests
{
    private static ContentCheckCriterionResult Criterion(
        string alias,
        ContentCheckStatus status,
        params ContentCheckTarget[] targets)
        => new()
        {
            Alias = alias,
            Name = alias,
            Status = status,
            Message = $"{status} on {alias}.",
            Targets = targets,
        };

    private static ContentCheckTarget Property(string alias) => new() { PropertyAlias = alias };

    public class HappyPath
    {
        // AC1. Given an Images result with `alt-not-placeholder` `Warn` and every other criterion `Pass`
        [TestFixture]
        public class GivenSummaryRowPerProblem : SummaryScenario
        {
            private ResolvedContentCheck _check = null!;

            [SetUp]
            public void SetUp()
            {
                NewDocument();
                _check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], _check)],
                    StoredFor(
                        _check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria:
                        [
                            Criterion("alt-present", ContentCheckStatus.Pass),
                            Criterion("alt-not-placeholder", ContentCheckStatus.Warn, Property("hero")),
                        ]));
            }

            // When the summary is built
            [Test]
            public void HasOneRowKeyedCheckKeyAltNotPlaceholder()
            {
                Assert.That(Summary.Suggestions.Select(r => r.Key), Is.EqualTo(new[] { $"{_check.CheckKey}:alt-not-placeholder" }));
            }
        }

        // AC2. Given a criterion result with three targets
        [TestFixture]
        public class GivenOnePlacePerTarget : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("alt-present", ContentCheckStatus.Warn, Property("a"), Property("b"), Property("c"))]));
            }

            // When the summary is built
            [Test]
            public void RowHasThreePlaces()
            {
                Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(3));
            }
        }

        // Quote line: a place carries the quote of its target, or of its target's element
        [TestFixture]
        public class GivenTargetsWithQuotes : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                var fromElement = new ContentCheckTarget
                {
                    PropertyAlias = "body",
                    Element = new ContentCheckTargetElement { Locator = "h2", Snippet = "<h2>Our services</h2>", Quote = "“Our services”" },
                };
                var fromField = new ContentCheckTarget { PropertyAlias = "intro", Quote = "“Lorem ipsum…”" };
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("not-empty", ContentCheckStatus.Warn, fromElement, fromField, Property("plain"))]));
            }

            [Test]
            public void EachPlaceHasItsOwnQuoteAndNoneWhenThereIsNone()
            {
                Assert.That(
                    Summary.Suggestions.Single().Places.Select(p => p.Quote),
                    Is.EqualTo(new string?[] { "“Our services”", "“Lorem ipsum…”", null }));
            }
        }

        // AC3. Given a target with an `element` locator
        [TestFixture]
        public class GivenElementLocatorInPlaces : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                var target = new ContentCheckTarget
                {
                    PropertyAlias = "body",
                    Element = new ContentCheckTargetElement { Locator = "img:nth-of-type(2)", Snippet = "<img>" },
                };
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("alt-present", ContentCheckStatus.Warn, target)]));
            }

            // When the summary is built
            [Test]
            public void PlaceCarriesLocator()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().Element?.Locator, Is.EqualTo("img:nth-of-type(2)"));
            }
        }
    }

    public class SadPath
    {
        // AC6. Given a topic whose criteria all pass
        [TestFixture]
        public class GivenPassingCriteriaGiveNoSummaryRow : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Pass,
                        propertyAlias: null,
                        criteria:
                        [
                            Criterion("alt-present", ContentCheckStatus.Pass),
                            Criterion("alt-not-placeholder", ContentCheckStatus.NotApplicable),
                        ]));
            }

            // When the summary is built
            [Test]
            public void HasNoRowTopic()
            {
                Assert.That(Summary.MustFix.Concat(Summary.Suggestions), Is.Empty);
            }
        }
    }

    public class EdgeCases
    {
        [TestFixture]
        public class GivenACriterionResultWithTwoIdenticalTargets : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("links", ContentCheckStatus.Warn, Property("body"), Property("body"))]));
            }

            [Test]
            public void RowHasOnePlace()
            {
                Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(1));
            }
        }

        [TestFixture]
        public class GivenTwoCriterionResultsSharingAnAliasOnDifferentTargets : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria:
                        [
                            Criterion("links", ContentCheckStatus.Warn, Property("body")),
                            Criterion("links", ContentCheckStatus.Warn, Property("summary")),
                        ]));
            }

            [Test]
            public void HaveOneRow()
            {
                Assert.That(Summary.Suggestions, Has.Count.EqualTo(1));
            }

            [Test]
            public void RowHoldsBothPlaces()
            {
                Assert.That(Summary.Suggestions.Single().Places.Select(p => p.PropertyAlias), Is.EquivalentTo(new[] { "body", "summary" }));
            }
        }

        [TestFixture]
        public class GivenTwoCriterionResultsSharingAnAliasOnTheSameTarget : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria:
                        [
                            Criterion("links", ContentCheckStatus.Warn, Property("body")),
                            Criterion("links", ContentCheckStatus.Warn, Property("body")),
                        ]));
            }

            [Test]
            public void RowHasOnePlace()
            {
                Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(1));
            }
        }

        [TestFixture]
        public class GivenAMandatoryTopicThatFailsWithOneCriterionOnlyWarning : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Mandatory);
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Fail,
                        propertyAlias: null,
                        criteria:
                        [
                            Criterion("alt-present", ContentCheckStatus.Fail, Property("hero")),
                            Criterion("alt-not-placeholder", ContentCheckStatus.Warn, Property("hero")),
                        ]));
            }

            [Test]
            public void TheFailingCriterionIsInMustFix()
            {
                Assert.That(Summary.MustFix.Select(r => r.Key.Split(':')[1]), Is.EqualTo(new[] { "alt-present" }));
            }

            [Test]
            public void TheWarningCriterionIsInSuggestions()
            {
                Assert.That(Summary.Suggestions.Select(r => r.Key.Split(':')[1]), Is.EqualTo(new[] { "alt-not-placeholder" }));
            }
        }

        [TestFixture]
        public class GivenAnElementOnlyTarget : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                var target = new ContentCheckTarget { Element = new ContentCheckTargetElement { Locator = "title", Snippet = "<title></title>" } };
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("title-present", ContentCheckStatus.Warn, target)]));
            }

            [Test]
            public void PlaceCarriesTheLocator()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().Element?.Locator, Is.EqualTo("title"));
            }

            [Test]
            public void RowIsWholePage()
            {
                Assert.That(Summary.Suggestions.Single().IsWholePage, Is.True);
            }
        }

        [TestFixture]
        public class GivenAnElementOnlyTargetWithNoPropertyAlias : SummaryScenario
        {
            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                var target = new ContentCheckTarget
                {
                    PropertyAlias = null,
                    Element = new ContentCheckTargetElement { Locator = "meta[name=description]", Snippet = "<meta>" },
                };
                Arrange(
                    [Target(Root, [], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        propertyAlias: null,
                        criteria: [Criterion("description-present", ContentCheckStatus.Warn, target)]));
            }

            [Test]
            public void RowHasOnePlace()
            {
                Assert.That(Summary.Suggestions.Single().Places, Has.Count.EqualTo(1));
            }

            [Test]
            public void PlaceHasTheLocator()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().Element?.Locator, Is.EqualTo("meta[name=description]"));
            }

            [Test]
            public void PlaceHasAnEmptyPropertyAlias()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().PropertyAlias, Is.Empty);
            }

            [Test]
            public void RowIsWholePage()
            {
                Assert.That(Summary.Suggestions.Single().IsWholePage, Is.True);
            }
        }

        [TestFixture]
        public class GivenACriterionTargetWithItsOwnPath : SummaryScenario
        {
            private ContentCheckLocationStep _targetStep = null!;

            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                _targetStep = Step("blocks", 2);
                var target = new ContentCheckTarget { PropertyAlias = "image", Path = [_targetStep] };
                var storedStep = Step("other", 1);
                var block = new InMemoryContentCheckSnapshot(storedStep.ElementKey, "element");
                Arrange(
                    [Target(Root, []), Target(block, [storedStep], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        path: [storedStep],
                        propertyAlias: null,
                        criteria: [Criterion("alt-present", ContentCheckStatus.Warn, target)]));
            }

            [Test]
            public void PlacePathComesFromTheTarget()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().Path.Select(s => s.ElementKey), Is.EqualTo(new[] { _targetStep.ElementKey }));
            }
        }

        // Only a criterion target names its own block path; a plain result's place is where its check resolved.
        [TestFixture]
        public class GivenAPlainResultTargetWithAPathOfItsOwn : SummaryScenario
        {
            private ContentCheckLocationStep _storedStep = null!;

            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                _storedStep = Step("blocks", 1);
                var block = new InMemoryContentCheckSnapshot(_storedStep.ElementKey, "element");
                Arrange(
                    [Target(Root, []), Target(block, [_storedStep], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        path: [_storedStep],
                        targets: [new ContentCheckTarget { PropertyAlias = "image", Path = [Step("other", 2)] }]));
            }

            [Test]
            public void PlacePathIsTheResultsPath()
            {
                Assert.That(Summary.Suggestions.Single().Places.Single().Path.Select(s => s.ElementKey), Is.EqualTo(new[] { _storedStep.ElementKey }));
            }
        }

        // A cascaded block's criterion target carries no path of its own: the place keeps the
        // result's full cascade path, outer block steps included.
        [TestFixture]
        public class GivenACriterionTargetWithNoPathOfItsOwn : SummaryScenario
        {
            private ContentCheckLocationStep _outer = null!;
            private ContentCheckLocationStep _inner = null!;

            [SetUp]
            public void SetUp()
            {
                NewDocument();
                var check = Check(RequirementLevel.Recommended);
                _outer = Step("rows", 1);
                _inner = Step("items", 1);
                var block = new InMemoryContentCheckSnapshot(_inner.ElementKey, "element");
                Arrange(
                    [Target(Root, []), Target(block, [_outer, _inner], check)],
                    StoredFor(
                        check,
                        ContentCheckStatus.Warn,
                        path: [_outer, _inner],
                        propertyAlias: null,
                        criteria: [Criterion("alt-present", ContentCheckStatus.Warn, new ContentCheckTarget { PropertyAlias = "image" })]));
            }

            [Test]
            public void PlacePathIsTheResultsFullCascadePath()
            {
                Assert.That(
                    Summary.Suggestions.Single().Places.Single().Path.Select(s => s.ElementKey),
                    Is.EqualTo(new[] { _outer.ElementKey, _inner.ElementKey }));
            }
        }
    }
}
