using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Markup;

namespace Umbraco.Community.ContentChecks.Core.Topics;

/// <summary>
/// Splits a markup topic's criterion results by where each problem element comes from.
/// </summary>
internal static class ContentCheckAttributionSorter
{
    /// <summary>
    /// Sorts one criterion result by where its problem elements come from. Elements that belong to
    /// the template are split into their own result, fixer <see cref="ContentCheckFixer.Template"/>,
    /// so the topic leaves them out and logs them. Elements from another page go in their own result: an
    /// element-only target, the other-page note on the message, and the status capped at
    /// <see cref="ContentCheckStatus.Warn"/>.
    /// Elements from the page's own fields get one target per matching field. A target with no
    /// element, or one this attribution doesn't know, is kept as it is.
    /// </summary>
    /// <param name="page">Where the page's elements come from.</param>
    /// <param name="result">A criterion result whose targets were made from page elements.</param>
    /// <returns>The results to report: the template part, the other-page part, then the rest, each only when it has targets.</returns>
    public static IReadOnlyList<ContentCheckCriterionResult> Sort(ContentCheckPageAttribution page, ContentCheckCriterionResult result)
    {
        var template = new List<ContentCheckTarget>();
        var otherPageTargets = new List<ContentCheckTarget>();
        var editor = new List<ContentCheckTarget>();
        ContentCheckElementAttribution? otherPage = null;

        foreach (var target in result.Targets)
        {
            if (target.Element is null || !page.TryGet(target.Element, out var attribution))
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
            results.Add(result.With(result.Status, result.Message, ContentCheckFixer.Template, template));
        }

        if (otherPage is not null)
        {
            results.Add(result.With(otherPage.CapStatus(result.Status), otherPage.AppendNote(result.Message), result.Fixer, otherPageTargets));
        }

        if (editor.Count > 0 || results.Count == 0)
        {
            results.Add(result.With(result.Status, result.Message, result.Fixer, editor));
        }

        return results;
    }
}
