using HtmlAgilityPack;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Markup;

/// <summary>
/// What an <see cref="IMarkupContentCheck"/> evaluates: the already-fetched markup for one
/// content item, plus the variant being checked. Mirrors <see cref="ContentCheckContext"/>
/// (<see cref="Content"/>/<see cref="Culture"/>/<see cref="Segment"/>), with <see cref="Markup"/>
/// added to carry the fetch outcome.
/// </summary>
public sealed class ContentCheckMarkupContext
{
    /// <summary>
    /// The content the markup was fetched for. Always the root content item — a markup check
    /// never runs against a nested element instance.
    /// </summary>
    public required IContentCheckSnapshot Content { get; init; }

    /// <summary>
    /// The culture being evaluated, or <c>null</c> for an invariant check.
    /// </summary>
    public string? Culture { get; init; }

    /// <summary>
    /// The segment being evaluated, or <c>null</c> for an unsegmented check.
    /// </summary>
    public string? Segment { get; init; }

    /// <summary>
    /// The fetch outcome. A check's base class (<see cref="MarkupContentCheckBase{TConfig}"/>)
    /// already short-circuits to <c>NotEvaluated</c> when this failed, so a check's own
    /// <c>EvaluateAsync</c> override can assume <see cref="ContentCheckMarkupResult.Success"/> is
    /// <c>true</c> and <see cref="ContentCheckMarkupResult.Html"/> is populated.
    /// </summary>
    public required ContentCheckMarkupResult Markup { get; init; }

    /// <summary>
    /// The parsed <see cref="Markup"/>, built at most once per check run and shared across every
    /// markup check in it — the same "fetch once per run" principle
    /// <see cref="Checks.ContentCheckRunner"/> already applies to the raw HTTP fetch itself,
    /// extended one level up so two structural checks in the same run don't each re-parse the same HTML. Only actually parses on first access
    /// (via <see cref="GetDocumentAsync"/>) — a check that never looks at page structure (a raw
    /// regex check, an AI-judged check wanting plain text) never pays the parse cost at all.
    /// </summary>
    public required Lazy<Task<HtmlDocument>> Document { get; init; }

    /// <summary>
    /// Gets the parsed document, parsing it on first access and reusing that same parse for
    /// every other markup check in the same run.
    /// </summary>
    /// <returns>The parsed document.</returns>
    public Task<HtmlDocument> GetDocumentAsync() => Document.Value;

    /// <summary>
    /// The checks in the run this context belongs to, so a check can tell whether another topic
    /// (and with which settings) will report something it would otherwise report too. Empty when
    /// a context is built by hand.
    /// </summary>
    internal IReadOnlyList<ResolvedContentCheck> RunChecks { get; init; } = [];

    /// <summary>
    /// The page model, shared across every markup check in the run like <see cref="Document"/>.
    /// Left unset (as in tests that build a context by hand), <see cref="GetPageModelAsync"/>
    /// builds one on first access from <see cref="Document"/>.
    /// </summary>
    internal Lazy<Task<ContentCheckPageModel>>? PageModel { get; init; }

    // Fallback used when no run-shared PageModel was supplied.
    private Lazy<Task<ContentCheckPageModel>>? _ownPageModel;

    /// <summary>
    /// Gets the page model, building it on first access and reusing it for every other markup
    /// check in the same run.
    /// </summary>
    /// <returns>The page model.</returns>
    internal Task<ContentCheckPageModel> GetPageModelAsync()
        => (PageModel ?? LazyInitializer.EnsureInitialized(ref _ownPageModel, () => CreatePageModel(Document))).Value;

    /// <summary>
    /// Creates the lazily built page model for a run's shared document.
    /// </summary>
    /// <param name="document">The run's shared lazy document.</param>
    /// <returns>The lazy page model.</returns>
    internal static Lazy<Task<ContentCheckPageModel>> CreatePageModel(Lazy<Task<HtmlDocument>> document)
        => new(async () => ContentCheckPageModel.Build(await document.Value));

    /// <summary>
    /// Where the page's elements come from, shared across every markup check in the run like
    /// <see cref="PageModel"/>. Left unset (as in tests that build a context by hand),
    /// <see cref="GetAttributionAsync"/> falls back to an attribution that matches no field.
    /// </summary>
    internal Lazy<Task<ContentCheckPageAttribution>>? Attribution { get; init; }

    // Fallback used when no run-shared Attribution was supplied.
    private Lazy<Task<ContentCheckPageAttribution>>? _ownAttribution;

    /// <summary>
    /// Gets where the page's elements come from, building it on first access and reusing it for
    /// every other markup check in the same run.
    /// </summary>
    /// <returns>The page attribution.</returns>
    internal Task<ContentCheckPageAttribution> GetAttributionAsync()
        => (Attribution ?? LazyInitializer.EnsureInitialized(ref _ownAttribution, () => new Lazy<Task<ContentCheckPageAttribution>>(async () =>
            ContentCheckPageAttribution.Build(await GetPageModelAsync(), ContentCheckAttributionIndex.Empty, Culture, Segment)))).Value;
}
