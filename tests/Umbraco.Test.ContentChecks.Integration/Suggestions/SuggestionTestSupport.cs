using Umbraco.Cms.Core.Models;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Policies;
using Umbraco.Community.ContentChecks.Core.Suggestions;

namespace Umbraco.Community.ContentChecks.Tests.Integration.Suggestions;

/// <summary>
/// An <see cref="IContentCheckSuggestionWriter"/> that answers from a script, in turn, and repeats its
/// last answer once the script runs out. Records every request. Places a top-level value as it is.
/// </summary>
internal sealed class ScriptedSuggestionWriter : IContentCheckSuggestionWriter
{
    private readonly Queue<ContentCheckSuggestionWriteResult> _script;
    private ContentCheckSuggestionWriteResult? _last;

    private ScriptedSuggestionWriter(IEnumerable<ContentCheckSuggestionWriteResult> script) => _script = new Queue<ContentCheckSuggestionWriteResult>(script);

    public List<ContentCheckSuggestionWriteRequest> Requests { get; } = [];

    public int WriteCalls => Requests.Count;

    public bool Available { get; set; } = true;

    /// <summary>When set, what <see cref="PlaceAsync"/> returns instead of placing the value.</summary>
    public string? PlacedAs { get; init; }

    public static ScriptedSuggestionWriter Writing(params string[] values)
        => new(values.Select(ContentCheckSuggestionWriteResult.Written));

    public static ScriptedSuggestionWriter WritingButPlacingAs(string placed, params string[] values)
        => new(values.Select(ContentCheckSuggestionWriteResult.Written)) { PlacedAs = placed };

    public static ScriptedSuggestionWriter Answering(params ContentCheckSuggestionWriteResult[] results) => new(results);

    public Task<bool> IsAvailableAsync(CancellationToken cancellationToken) => Task.FromResult(Available);

    public Task<ContentCheckSuggestionWriteResult> WriteAsync(
        ContentCheckSuggestionWriteRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        _last = _script.Count > 0 ? _script.Dequeue() : _last ?? throw new InvalidOperationException("The writer has no script.");
        return Task.FromResult(_last);
    }

    public Task<string?> PlaceAsync(
        IContent page,
        string? rootValue,
        IReadOnlyList<ContentCheckLocationStep> path,
        string fieldAlias,
        string editorAlias,
        string value,
        string? culture,
        string? segment,
        CancellationToken cancellationToken)
        => PlacedAs is not null
            ? Task.FromResult<string?>(PlacedAs)
            : path.Count == 0
            ? Task.FromResult<string?>(value)
            : throw new NotSupportedException("The scripted writer only places top-level values.");
}

/// <summary>Fails a property's value unless it contains a word. A Free check that names the property.</summary>
[ContentCheck(CheckAlias, "Contains text")]
internal sealed class ContainsTextCheck : PropertyContentCheckBase<ContainsTextCheck.Config>
{
    public const string CheckAlias = "test-contains-text";

    public ContainsTextCheck(IContentCheckInfrastructure infrastructure)
        : base(infrastructure)
    {
    }

    public override string Description => "Fails unless the property's value contains a word.";

    protected override Task<ContentCheckResult> EvaluateAsync(
        ContentCheckContext context, Config config, CancellationToken cancellationToken)
    {
        var target = new ContentCheckTarget { PropertyAlias = config.PropertyAlias, Culture = context.Culture, Segment = context.Segment };
        var value = context.Content.GetValue<string>(config.PropertyAlias, context.Culture, context.Segment) ?? string.Empty;
        return Task.FromResult(value.Contains(config.Text, StringComparison.OrdinalIgnoreCase)
            ? new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "Has the text.", Targets = [target] }
            : new ContentCheckResult
            {
                Status = ContentCheckStatus.Fail,
                Message = "Lacks the text.",
                Instruction = $"Mention \"{config.Text}\"",
                Targets = [target],
            });
    }

    public sealed class Config
    {
        public string PropertyAlias { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;
    }
}

/// <summary>
/// Like <see cref="ContainsTextCheck"/> but Metered, as a paid AI rubric is. Records each run with the
/// text it was set to look for and the value it read.
/// </summary>
[ContentCheck(CheckAlias, "Metered contains text", Cost = ContentCheckCost.Metered)]
internal sealed class MeteredContainsTextCheck : PropertyContentCheckBase<MeteredContainsTextCheck.Config>
{
    public const string CheckAlias = "test-metered-contains-text";

    public MeteredContainsTextCheck(IContentCheckInfrastructure infrastructure)
        : base(infrastructure)
    {
    }

    public static System.Collections.Concurrent.ConcurrentQueue<(string Text, string Value)> Runs { get; } = new();

    public override string Description => "Fails unless the property's value contains a word. Costs money to run.";

    protected override Task<ContentCheckResult> EvaluateAsync(
        ContentCheckContext context, Config config, CancellationToken cancellationToken)
    {
        var target = new ContentCheckTarget { PropertyAlias = config.PropertyAlias, Culture = context.Culture, Segment = context.Segment };
        var value = context.Content.GetValue<string>(config.PropertyAlias, context.Culture, context.Segment) ?? string.Empty;
        Runs.Enqueue((config.Text, value));
        return Task.FromResult(value.Contains(config.Text, StringComparison.OrdinalIgnoreCase)
            ? new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "Has the text.", Targets = [target] }
            : new ContentCheckResult
            {
                Status = ContentCheckStatus.Fail,
                Message = "Lacks the text.",
                Instruction = $"Mention \"{config.Text}\"",
                Targets = [target],
            });
    }

    public sealed class Config
    {
        public string PropertyAlias { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;
    }
}

/// <summary>Fails a property's value when it is longer than a limit. A Free check that names the property.</summary>
[ContentCheck(CheckAlias, "At most characters")]
internal sealed class AtMostCharactersCheck : PropertyContentCheckBase<AtMostCharactersCheck.Config>
{
    public const string CheckAlias = "test-at-most-characters";

    public AtMostCharactersCheck(IContentCheckInfrastructure infrastructure)
        : base(infrastructure)
    {
    }

    public override string Description => "Fails when the property's value is too long.";

    protected override Task<ContentCheckResult> EvaluateAsync(
        ContentCheckContext context, Config config, CancellationToken cancellationToken)
    {
        var target = new ContentCheckTarget { PropertyAlias = config.PropertyAlias, Culture = context.Culture, Segment = context.Segment };
        var value = context.Content.GetValue<string>(config.PropertyAlias, context.Culture, context.Segment) ?? string.Empty;
        return Task.FromResult(value.Length <= config.Max
            ? new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "Short enough.", Targets = [target] }
            : new ContentCheckResult
            {
                Status = ContentCheckStatus.Fail,
                Message = "Too long.",
                Instruction = $"Shorten it to {config.Max} characters",
                Targets = [target],
            });
    }

    public sealed class Config
    {
        public string PropertyAlias { get; set; } = string.Empty;

        public int Max { get; set; }
    }
}

/// <summary>A check that reads the saved page's HTML, such as image alt text. Never run by a re-check.</summary>
[ContentCheck(CheckAlias, "Image alt text", Cost = ContentCheckCost.Metered)]
internal sealed class FakeImageAltTextCheck : Core.Markup.MarkupContentCheckBase<FakeImageAltTextCheck.Config>
{
    public const string CheckAlias = "test-image-alt-text";

    public FakeImageAltTextCheck(IContentCheckInfrastructure infrastructure)
        : base(infrastructure)
    {
    }

    public override string Description => "Fails images with no alt text.";

    protected override Task<ContentCheckResult> EvaluateAsync(
        Core.Markup.ContentCheckMarkupContext context, Config config, CancellationToken cancellationToken)
        => throw new InvalidOperationException("A re-check must never run a markup check.");

    public sealed class Config
    {
    }
}
