using Umbraco.Community.ContentChecks.Core.Config;

namespace Umbraco.Community.ContentChecks.Core.Checks.Examples;

/// <summary>
/// Configuration for <see cref="RequiredPropertyCheck"/>.
/// </summary>
public class RequiredPropertyCheckConfig
{
    /// <summary>
    /// The alias of the property that must have a value.
    /// </summary>
    [ContentCheckField(
        Label = "Property alias",
        Description = "The property that must have a value.",
        SortOrder = 1)]
    public string PropertyAlias { get; set; } = string.Empty;
}

/// <summary>
/// Proving check A (<c>Free</c> + <c>Deterministic</c>): fails when a configured property has no
/// value. Exercises <see cref="ContentCheckStatus.NotApplicable"/> (via <see cref="IContentCheckSnapshot.HasProperty"/>),
/// <see cref="ContentCheckStatus.Fail"/>/<see cref="ContentCheckStatus.Pass"/>, and <see cref="ContentCheckTarget"/>.
/// </summary>
[ContentCheck(CheckAlias, "Required property")]
public sealed class RequiredPropertyCheck : PropertyContentCheckBase<RequiredPropertyCheckConfig>
{
    /// <summary>
    /// The alias of this check type. The Checks view finishes this check's "Add ..." instruction with
    /// where the field is, so it needs to know which rows are this check's.
    /// </summary>
    internal const string CheckAlias = "required-property";

    /// <inheritdoc />
    public override string Description => "Fails when a given property has no value.";

    /// <summary>
    /// Initializes a new instance of the <see cref="RequiredPropertyCheck"/> class.
    /// </summary>
    /// <param name="infrastructure">The check infrastructure dependencies.</param>
    public RequiredPropertyCheck(IContentCheckInfrastructure infrastructure)
        : base(infrastructure)
    {
    }

    /// <inheritdoc />
    protected override string? DescribeDefaultInstruction(RequiredPropertyCheckConfig config)
        => string.IsNullOrEmpty(config.PropertyAlias) ? null : $"Add {EnglishWording.WithArticle(config.PropertyAlias)}";

    /// <inheritdoc />
    protected override Task<ContentCheckResult> EvaluateAsync(
        ContentCheckContext context,
        RequiredPropertyCheckConfig config,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(config.PropertyAlias))
        {
            return Task.FromResult(new ContentCheckResult
            {
                Status = ContentCheckStatus.NotApplicable,
                Message = "No property alias configured.",
            });
        }

        var target = new ContentCheckTarget
        {
            PropertyAlias = config.PropertyAlias,
            Culture = context.Culture,
            Segment = context.Segment,
        };

        if (!context.Content.HasProperty(config.PropertyAlias))
        {
            return Task.FromResult(new ContentCheckResult
            {
                Status = ContentCheckStatus.NotApplicable,
                Message = $"This content type has no '{config.PropertyAlias}' property.",
                Targets = [target],
            });
        }

        var value = context.Content.GetValue<string>(config.PropertyAlias, context.Culture, context.Segment);

        return Task.FromResult(string.IsNullOrWhiteSpace(value)
            ? new ContentCheckResult
            {
                Status = ContentCheckStatus.Fail,
                Message = $"'{config.PropertyAlias}' has no value.",
                Instruction = $"Add {EnglishWording.WithArticle(DescribeProperty(context.Content, config.PropertyAlias))}",
                Targets = [target],
            }
            : new ContentCheckResult
            {
                Status = ContentCheckStatus.Pass,
                Message = $"'{config.PropertyAlias}' has a value.",
                Targets = [target],
            });
    }

    /// <summary>
    /// The property's display name for use mid-sentence ("Meta description" becomes "meta description"),
    /// or the alias when the snapshot has no display name.
    /// </summary>
    private static string DescribeProperty(IContentCheckSnapshot content, string alias)
    {
        var name = content.GetPropertyName(alias);
        return string.IsNullOrWhiteSpace(name) ? alias : EnglishWording.MidSentence(name);
    }
}
