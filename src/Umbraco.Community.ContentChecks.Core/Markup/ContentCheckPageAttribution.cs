using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// Sorts every image, link and heading in a page between the page's fields, another page and the
/// template, by position first and matching second. Content-area elements match first and use up
/// each field occurrence; what is left is offered to the elements outside the content area.
/// </summary>
internal sealed class ContentCheckPageAttribution
{
    private readonly Dictionary<int, ContentCheckElementAttribution> _byPosition;
    private readonly Dictionary<ContentCheckTargetElement, ContentCheckElementAttribution> _byTargetElement;

    private ContentCheckPageAttribution(
        bool hasContentArea,
        Dictionary<int, ContentCheckElementAttribution> byPosition,
        IEnumerable<ContentCheckPageElement> elements)
    {
        HasContentArea = hasContentArea;
        _byPosition = byPosition;

        // Targets made with ToTargetElement() are found again by reference, so elements that share
        // a locator (duplicates) keep their own attribution.
        _byTargetElement = new Dictionary<ContentCheckTargetElement, ContentCheckElementAttribution>(ReferenceEqualityComparer.Instance);
        foreach (var element in elements.Where(e => byPosition.ContainsKey(e.Position)))
        {
            _byTargetElement[element.ToTargetElement()] = byPosition[element.Position];
        }
    }

    /// <summary>
    /// Gets a value indicating whether the page has a content area. Without one, only elements
    /// that match a field come from the editor.
    /// </summary>
    public bool HasContentArea { get; }

    /// <summary>
    /// Attributes every element of a page.
    /// </summary>
    /// <param name="model">The page model.</param>
    /// <param name="index">What the page's fields say it shows.</param>
    /// <param name="culture">The run's culture, for the targets.</param>
    /// <param name="segment">The run's segment, for the targets.</param>
    /// <returns>The attribution.</returns>
    public static ContentCheckPageAttribution Build(
        ContentCheckPageModel model,
        ContentCheckAttributionIndex index,
        string? culture,
        string? segment)
    {
        var result = new Dictionary<int, ContentCheckElementAttribution>();

        Attribute(ContentCheckAttributionKind.Image, model.Images, e => ContentCheckAttributionIndex.NormalizeImage(e.Node.GetAttributeValue("src", string.Empty)));
        Attribute(ContentCheckAttributionKind.Link, model.Links.Concat(model.AnchorsWithoutHref).ToList(), e => ContentCheckAttributionIndex.NormalizeLink(e.Node.GetAttributeValue("href", string.Empty)));
        Attribute(ContentCheckAttributionKind.Heading, model.Headings, e => ContentCheckAttributionIndex.NormalizeHeading(HtmlEntity.DeEntitize(e.Node.InnerText)));

        return new ContentCheckPageAttribution(model.ContentArea is not null, result, model.Images.Concat(model.Links).Concat(model.AnchorsWithoutHref).Concat(model.Headings));

        void Attribute(ContentCheckAttributionKind kind, IReadOnlyList<ContentCheckPageElement> elements, Func<ContentCheckPageElement, string> keyOf)
        {
            var candidates = index.Occurrences
                .Select((occurrence, i) => (occurrence, i))
                .Where(x => x.occurrence.Kind == kind)
                .ToLookup(x => x.occurrence.Key, StringComparer.Ordinal);
            var used = new HashSet<int>();
            var keyed = elements.Select(e => (Element: e, Key: keyOf(e))).ToList();

            // Pass 1: the content area claims occurrences first. Pass 2: everything else, from the leftovers.
            if (model.ContentArea is not null)
            {
                Match(keyed.Where(k => k.Element.InContentArea).ToList());
            }

            Match(keyed.Where(k => !result.ContainsKey(k.Element.Position)).ToList());

            // Still unmatched: from another page inside the content area, the template anywhere else.
            // An empty heading, or a link with no href, has nothing to match a field with, so one in the
            // content area stays with the editor, so that "not-empty" and "crawlable" can fail. Other kinds keep the other-page rule.
            foreach (var (element, key) in keyed.Where(k => !result.ContainsKey(k.Element.Position)))
            {
                var origin = !element.InContentArea
                    ? ContentCheckAttributionOrigin.Template
                    : kind is ContentCheckAttributionKind.Heading or ContentCheckAttributionKind.Link && key.Length == 0 ? ContentCheckAttributionOrigin.Field : ContentCheckAttributionOrigin.OtherPage;
                result[element.Position] = ElementOnly(element, origin);
            }

            void Match(List<(ContentCheckPageElement Element, string Key)> pass)
            {
                foreach (var group in pass.GroupBy(k => k.Key, StringComparer.Ordinal))
                {
                    var members = group.ToList();
                    for (var i = 0; i < members.Count; i++)
                    {
                        var element = members[i].Element;
                        var free = group.Key.Length == 0
                            ? []
                            : candidates[group.Key].Where(c => !used.Contains(c.i)).ToList();

                        // The last element of a group takes every field left; the others one each.
                        var taken = i == members.Count - 1 ? free : free.Take(1).ToList();
                        if (taken.Count > 0)
                        {
                            foreach (var (_, occurrenceIndex) in taken)
                            {
                                used.Add(occurrenceIndex);
                            }

                            result[element.Position] = FromFields(element, taken.Select(t => t.occurrence).ToList(), culture, segment);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Gets where an element comes from.
    /// </summary>
    /// <param name="element">An element of the page model this attribution was built from.</param>
    /// <returns>The attribution; the template when the element isn't known.</returns>
    public ContentCheckElementAttribution Get(ContentCheckPageElement element)
        => _byPosition.TryGetValue(element.Position, out var attribution)
            ? attribution
            : ElementOnly(element, ContentCheckAttributionOrigin.Template);

    /// <summary>
    /// Sorts one criterion result by where its problem elements come from. Elements that belong to
    /// the template are split into their own result, fixer <see cref="ContentCheckFixer.Template"/>,
    /// so the topic leaves them out and logs them. Elements from another page go in their own result: an
    /// element-only target, the other-page note on the message, and the status capped at
    /// <see cref="ContentCheckStatus.Warn"/>.
    /// Elements from the page's own fields get one target per matching field. A target with no
    /// element, or one this attribution doesn't know, is kept as it is.
    /// </summary>
    /// <param name="result">A criterion result whose targets were made from page elements.</param>
    /// <returns>The results to report: the template part, the other-page part, then the rest, each only when it has targets.</returns>
    public IReadOnlyList<ContentCheckCriterionResult> Sort(ContentCheckCriterionResult result)
    {
        var template = new List<ContentCheckTarget>();
        var otherPageTargets = new List<ContentCheckTarget>();
        var editor = new List<ContentCheckTarget>();
        ContentCheckElementAttribution? otherPage = null;

        foreach (var target in result.Targets)
        {
            if (target.Element is null || !_byTargetElement.TryGetValue(target.Element, out var attribution))
            {
                editor.Add(target);
            }
            else if (attribution.Origin == ContentCheckAttributionOrigin.Template)
            {
                template.Add(target);
            }
            else if (attribution.Origin == ContentCheckAttributionOrigin.OtherPage)
            {
                otherPage = attribution;
                otherPageTargets.Add(target);
            }
            else
            {
                editor.AddRange(attribution.Targets);
            }
        }

        if (template.Count == 0 && otherPageTargets.Count == 0 && editor.SequenceEqual(result.Targets))
        {
            return [result];
        }

        var results = new List<ContentCheckCriterionResult>();
        if (template.Count > 0)
        {
            results.Add(Copy(result, result.Status, result.Message, ContentCheckFixer.Template, template));
        }

        if (otherPage is not null)
        {
            results.Add(Copy(result, otherPage.CapStatus(result.Status), otherPage.AppendNote(result.Message), result.Fixer, otherPageTargets));
        }

        if (editor.Count > 0 || results.Count == 0)
        {
            results.Add(Copy(result, result.Status, result.Message, result.Fixer, editor));
        }

        return results;
    }

    private static ContentCheckCriterionResult Copy(
        ContentCheckCriterionResult result,
        ContentCheckStatus status,
        string message,
        ContentCheckFixer? fixer,
        IReadOnlyList<ContentCheckTarget> targets)
        => new()
        {
            Alias = result.Alias,
            Name = result.Name,
            Status = status,
            Message = message,
            Instruction = result.Instruction,
            Fixer = fixer,
            Targets = targets,
        };

    private static ContentCheckElementAttribution FromFields(
        ContentCheckPageElement element,
        IReadOnlyList<ContentCheckOccurrence> occurrences,
        string? culture,
        string? segment)
    {
        var targets = new List<ContentCheckTarget>();
        var seen = new HashSet<(string?, string)>();
        foreach (var field in occurrences.Select(o => o.Field))
        {
            if (field is null)
            {
                // The node name: no property to point at.
                if (seen.Add((null, string.Empty)))
                {
                    targets.Add(new ContentCheckTarget { Culture = culture, Element = element.ToTargetElement() });
                }

                continue;
            }

            var path = field.Path.Count == 0 ? null : field.Path;
            var pathKey = string.Join('/', field.Path.Select(s => $"{s.PropertyAlias}:{s.ElementKey}"));
            if (seen.Add((field.Alias, pathKey)))
            {
                targets.Add(new ContentCheckTarget
                {
                    PropertyAlias = field.Alias,
                    Path = path,
                    Element = element.ToTargetElement(),
                    Culture = culture,
                    Segment = segment,
                });
            }
        }

        return new ContentCheckElementAttribution { Origin = ContentCheckAttributionOrigin.Field, Targets = targets };
    }

    private static ContentCheckElementAttribution ElementOnly(ContentCheckPageElement element, ContentCheckAttributionOrigin origin)
        => new()
        {
            Origin = origin,
            Targets = [new ContentCheckTarget { Element = element.ToTargetElement() }],
        };
}
