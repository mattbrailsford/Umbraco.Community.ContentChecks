using System.Reflection;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Core.Criteria;

/// <summary>
/// Base class for criteria. Reads the identity and defaults from <see cref="ContentCheckCriterionAttribute"/>
/// and hands the derived class typed items and typed settings.
/// </summary>
/// <typeparam name="TItem">The type of item the topic collects.</typeparam>
/// <typeparam name="TConfig">The criterion's settings type.</typeparam>
internal abstract class ContentCheckCriterionBase<TItem, TConfig> : IContentCheckCriterion
    where TConfig : class, new()
{
    private readonly ContentCheckCriterionAttribute _attribute;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckCriterionBase{TItem, TConfig}"/> class.
    /// </summary>
    /// <exception cref="InvalidOperationException">The class has no <see cref="ContentCheckCriterionAttribute"/>.</exception>
    protected ContentCheckCriterionBase()
    {
        _attribute = GetType().GetCustomAttribute<ContentCheckCriterionAttribute>(inherit: false)
            ?? throw new InvalidOperationException(
                $"{GetType().FullName} must be marked with [{nameof(ContentCheckCriterionAttribute)[..^"Attribute".Length]}].");
    }

    /// <inheritdoc />
    public string Alias => _attribute.Alias;

    /// <inheritdoc />
    public string Name => _attribute.Name;

    /// <inheritdoc />
    public string Description => _attribute.Description;

    /// <inheritdoc />
    public string TopicAlias => _attribute.TopicAlias;

    /// <inheritdoc />
    public string? Group => _attribute.Group;

    /// <inheritdoc />
    public ContentCheckFixer Fixer => _attribute.Fixer;

    /// <inheritdoc />
    public ContentCheckStatus DefaultStatus => _attribute.DefaultStatus;

    /// <inheritdoc />
    public bool DefaultOn => _attribute.DefaultOn;

    /// <inheritdoc />
    public Type ConfigType => typeof(TConfig);

    /// <inheritdoc />
    public Type ItemType => typeof(TItem);

    /// <summary>
    /// Judges the topic's items.
    /// </summary>
    /// <param name="items">The items the topic collected.</param>
    /// <param name="config">The criterion's settings.</param>
    /// <param name="context">What is known about the content being checked.</param>
    /// <returns>The criterion results, empty when there is nothing to report.</returns>
    public abstract IReadOnlyList<ContentCheckCriterionResult> Evaluate(
        IReadOnlyList<TItem> items,
        TConfig config,
        ContentCheckCriterionContext context);

    /// <summary>
    /// Builds a result carrying this criterion's alias and name.
    /// </summary>
    /// <param name="status">The status to report.</param>
    /// <param name="message">The technical message.</param>
    /// <param name="instruction">What the editor should do.</param>
    /// <param name="targets">The places the problem is.</param>
    /// <returns>The result.</returns>
    protected ContentCheckCriterionResult Result(
        ContentCheckStatus status,
        string message,
        string? instruction = null,
        IReadOnlyList<ContentCheckTarget>? targets = null)
        => new()
        {
            Alias = Alias,
            Name = Name,
            Status = status,
            Message = message,
            Instruction = instruction,
            Targets = targets ?? [],
        };

    /// <inheritdoc />
    IReadOnlyList<ContentCheckCriterionResult> IContentCheckCriterion.Evaluate(
        IReadOnlyList<object> items,
        object config,
        ContentCheckCriterionContext context)
        => Evaluate(items.Cast<TItem>().ToList(), (TConfig)config, context);
}
