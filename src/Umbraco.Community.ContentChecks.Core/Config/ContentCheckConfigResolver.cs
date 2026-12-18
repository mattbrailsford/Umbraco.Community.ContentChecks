using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Default implementation of <see cref="IContentCheckConfigResolver"/>. Trimmed port of
/// Umbraco.AI's <c>AIEditableModelResolver</c>: JSON round-trip plus DataAnnotations validation
/// via the schema, with the app-settings config-variable substitution (<c>$Key:Path</c>) this
/// package has no use for cut entirely.
/// </summary>
internal sealed class ContentCheckConfigResolver : IContentCheckConfigResolver
{
    /// <inheritdoc />
    public TConfig? ResolveModel<TConfig>(object? data, ContentCheckConfigSchema? schema = null)
        where TConfig : class, new()
        => (TConfig?)ResolveModel(typeof(TConfig), data, schema);

    /// <inheritdoc />
    public object? ResolveModel(Type configType, object? data, ContentCheckConfigSchema? schema = null)
    {
        if (data is null)
        {
            return null;
        }

        object? deserialized = data is JsonElement jsonElement
            ? jsonElement.Deserialize(configType, JsonSerializerOptions.Web)
            : JsonSerializer.Deserialize(
                JsonSerializer.Serialize(data, JsonSerializerOptions.Web),
                configType,
                JsonSerializerOptions.Web);

        if (deserialized is not null)
        {
            ValidateModel(deserialized, schema);
        }

        return deserialized;
    }

    /// <summary>
    /// Runs each field's validation rules against the matching property of <paramref name="model"/>.
    /// Fields without a <see cref="ContentCheckField.PropertyName"/> are skipped. Shared by the
    /// run-time check (<see cref="ResolveModel(Type, object?, ContentCheckConfigSchema?)"/>) and
    /// the save-time check, so the rules live in one place.
    /// </summary>
    /// <param name="model">The deserialized config.</param>
    /// <param name="fields">The fields whose rules to run.</param>
    /// <returns>One entry per failed rule; empty when the model is valid.</returns>
    internal static IReadOnlyList<ContentCheckFieldError> CollectErrors(object model, IEnumerable<ContentCheckField> fields)
    {
        var modelType = model.GetType();
        var errors = new List<ContentCheckFieldError>();

        foreach (var field in fields)
        {
            if (string.IsNullOrEmpty(field.PropertyName))
            {
                continue;
            }

            var property = modelType.GetProperty(field.PropertyName);
            if (property is null)
            {
                continue;
            }

            var value = property.GetValue(model);
            var label = DisplayLabel(field);

            foreach (var validationRule in field.ValidationRules)
            {
                var validationContext = new ValidationContext(model)
                {
                    MemberName = field.PropertyName,
                    DisplayName = label,
                };

                var validationResult = validationRule.GetValidationResult(value, validationContext);
                if (validationResult != ValidationResult.Success)
                {
                    errors.Add(new ContentCheckFieldError(
                        field.Key,
                        label,
                        validationResult?.ErrorMessage ?? $"Validation failed for {label}"));
                }
            }
        }

        return errors;
    }

    /// <summary>
    /// The label to show in a server-side message. A field with no explicit label carries a
    /// localization key (<c>#...</c>) only the backoffice can resolve, so its property name is
    /// split into words instead.
    /// </summary>
    private static string DisplayLabel(ContentCheckField field)
    {
        if (!field.Label.StartsWith('#'))
        {
            return field.Label;
        }

        var name = string.IsNullOrEmpty(field.PropertyName) ? field.Key : field.PropertyName;
        var spaced = Regex.Replace(name, "(?<=[a-z0-9])(?=[A-Z])", " ");
        return spaced.Length == 0 ? spaced : char.ToUpperInvariant(spaced[0]) + spaced[1..].ToLowerInvariant();
    }

    private static void ValidateModel(object model, ContentCheckConfigSchema? schema)
    {
        if (schema is null)
        {
            return;
        }

        var errors = CollectErrors(model, schema.Fields);
        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Validation failed for config '{schema.Type.Name}':\n{string.Join('\n', errors.Select(e => e.Message))}");
        }
    }
}
