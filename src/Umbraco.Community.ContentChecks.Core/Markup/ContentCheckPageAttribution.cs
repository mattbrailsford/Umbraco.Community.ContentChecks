using System.Diagnostics.CodeAnalysis;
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
    /// <param name="ownHosts">Makes an absolute address on one of the site's own hosts relative, or <c>null</c> for none.</param>
    /// <returns>The attribution.</returns>
    public static ContentCheckPageAttribution Build(
        ContentCheckPageModel model,
        ContentCheckAttributionIndex index,
        string? culture,
        string? segment,
        ContentCheckOwnHostNormalizer? ownHosts = null)
    {
        ownHosts ??= ContentCheckOwnHostNormalizer.None;
        var result = new Dictionary<int, ContentCheckElementAttribution>();

        Attribute(ContentCheckAttributionKind.Image, model.Images, e => ContentCheckAttributionIndex.NormalizeImage(e.Node.GetAttributeValue("src", string.Empty), ownHosts));
        Attribute(ContentCheckAttributionKind.Link, model.Links.Concat(model.AnchorsWithoutHref).ToList(), e => ContentCheckAttributionIndex.NormalizeLink(e.Node.GetAttributeValue("href", string.Empty), ownHosts));
        Attribute(ContentCheckAttributionKind.Heading, model.Headings, e => ContentCheckAttributionIndex.NormalizeText(HtmlEntity.DeEntitize(e.Node.InnerText)));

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
    /// Finds where a result target's page element comes from.
    /// </summary>
    /// <param name="element">A target element made with <c>ToTargetElement()</c> from this attribution's page model.</param>
    /// <param name="attribution">The attribution, when the element is known.</param>
    /// <returns><c>true</c> when the element is known to this attribution.</returns>
    public bool TryGet(ContentCheckTargetElement element, [NotNullWhen(true)] out ContentCheckElementAttribution? attribution)
        => _byTargetElement.TryGetValue(element, out attribution);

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
