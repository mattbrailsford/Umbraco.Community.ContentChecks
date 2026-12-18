using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Umbraco.Community.ContentChecks.Core.Criteria;

namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Default implementation of <see cref="IContentCheckConfigSchemaBuilder"/>. Trimmed port of
/// Umbraco.AI's <c>AIEditableModelSchemaBuilder</c>: drops the sensitive-field/masked-editor
/// inference and the app-settings config-variable substitution this package has no use for (no
/// check configuration is a secret — an AI-judged check references an Umbraco.AI profile by
/// alias; the profile owns the credential).
/// </summary>
internal sealed class ContentCheckConfigSchemaBuilder : IContentCheckConfigSchemaBuilder
{
    /// <inheritdoc />
    public ContentCheckConfigSchema BuildForType<TConfig>(string checkTypeAlias)
        where TConfig : class
        => BuildForType(typeof(TConfig), checkTypeAlias);

    /// <inheritdoc />
    public ContentCheckConfigSchema BuildForType(Type configType, string checkTypeAlias)
    {
        var properties = configType.GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var configInstance = Activator.CreateInstance(configType);

        var fields = properties
            .Select(property => BuildFieldForProperty(property, checkTypeAlias, configInstance))
            .ToList();

        return new ContentCheckConfigSchema(configType, fields);
    }

    /// <summary>
    /// Builds the fields a criterion adds to its topic's schema: an "On" toggle, then one field per
    /// settings property. Keys are dotted paths, <c>criteria.&lt;alias&gt;.enabled</c> and
    /// <c>criteria.&lt;alias&gt;.&lt;field&gt;</c>; the key alone says where the value nests.
    /// </summary>
    /// <param name="criterion">The criterion.</param>
    /// <param name="group">The resolved group label key the fields sit in.</param>
    /// <param name="sortOrder">The next sort order to hand out; advanced past the fields built.</param>
    /// <returns>The criterion's fields, in display order.</returns>
    internal static IReadOnlyList<ContentCheckField> BuildCriterionFields(IContentCheckCriterion criterion, string group, ref int sortOrder)
    {
        var prefix = ContentCheckCriterionBlock.KeyPrefix(criterion.Alias);
        var fields = new List<ContentCheckField>
        {
            new()
            {
                Key = prefix + ContentCheckCriterionBlock.EnabledKey,
                Label = criterion.Name,
                Description = criterion.Description,
                PropertyType = typeof(bool),
                EditorUiAlias = "Umb.PropertyEditorUi.Toggle",
                DefaultValue = criterion.DefaultOn,
                SortOrder = sortOrder++,
                Group = group,
            },
        };

        var configInstance = Activator.CreateInstance(criterion.ConfigType);
        foreach (var property in criterion.ConfigType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            var field = BuildFieldForProperty(property, criterion.Alias, configInstance, prefix);

            // The property name belongs to the criterion's config type, not the topic's, so
            // topic-level validation must not look it up on the topic's own config.
            field.PropertyName = null;
            field.SortOrder = sortOrder++;
            field.Group = group;

            // A criterion's settings only matter while the criterion is on.
            field.VisibleWhen = new ContentCheckFieldCondition { Key = prefix + ContentCheckCriterionBlock.EnabledKey, Values = [true] };
            fields.Add(field);
        }

        return fields;
    }

    private static ContentCheckField BuildFieldForProperty(PropertyInfo property, string checkTypeAlias, object? configInstance, string keyPrefix = "")
    {
        var attr = property.GetCustomAttribute<ContentCheckFieldAttribute>();
        var key = keyPrefix + ToCamelCase(property.Name);
        var checkKey = ToCamelCase(checkTypeAlias);

        object? defaultValue = null;
        if (configInstance is not null && property.CanRead)
        {
            try
            {
                defaultValue = property.GetValue(configInstance);
            }
            catch
            {
                // If we can't read the property value, just leave it as null.
            }
        }

        return new ContentCheckField
        {
            Key = key,
            PropertyName = property.Name,
            PropertyType = property.PropertyType,
            Label = attr?.Label ?? $"#ccFields_{checkKey}{property.Name}Label",
            Description = attr?.Description ?? $"#ccFields_{checkKey}{property.Name}Description",
            EditorUiAlias = attr?.EditorUiAlias ?? InferEditorUiAlias(property.PropertyType),
            EditorConfig = BuildEditorConfig(property, attr),
            DefaultValue = defaultValue,
            ValidationRules = InferValidationAttributes(property),
            SortOrder = attr?.SortOrder ?? 0,
            Group = string.IsNullOrWhiteSpace(attr?.Group) ? null : ToGroupKey(attr.Group),
        };
    }

    /// <summary>
    /// The editor config for a field: the attribute's own config, plus <c>min</c> and <c>max</c>
    /// from a <see cref="RangeAttribute"/>, so the number input enforces the same limits the
    /// server does. A value the attribute sets itself wins.
    /// </summary>
    private static JsonElement? BuildEditorConfig(PropertyInfo property, ContentCheckFieldAttribute? attr)
    {
        var entries = new List<JsonObject>();
        if (attr?.EditorConfig is { Length: > 0 } editorConfig)
        {
            var parsed = JsonSerializer.Deserialize<JsonElement>(editorConfig, JsonSerializerOptions.Web);
            if (parsed.ValueKind != JsonValueKind.Array)
            {
                return parsed;
            }

            entries.AddRange(parsed.EnumerateArray().Select(e => JsonNode.Parse(e.GetRawText())!.AsObject()));
        }

        if (property.GetCustomAttribute<RangeAttribute>() is { } range)
        {
            AddIfMissing(entries, "min", range.Minimum);
            AddIfMissing(entries, "max", range.Maximum);
        }

        return entries.Count == 0
            ? null
            : JsonSerializer.SerializeToElement(entries, JsonSerializerOptions.Web);
    }

    private static void AddIfMissing(List<JsonObject> entries, string alias, object value)
    {
        if (!entries.Any(e => e["alias"]?.GetValue<string>() == alias))
        {
            entries.Add(new JsonObject { ["alias"] = alias, ["value"] = JsonValue.Create(Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture)) });
        }
    }

    /// <summary>
    /// Picks the editor to render a field with when its <see cref="ContentCheckFieldAttribute"/>
    /// does not name one explicitly.
    /// </summary>
    private static string InferEditorUiAlias(Type type)
    {
        var underlyingType = Nullable.GetUnderlyingType(type) ?? type;

        if (underlyingType == typeof(string))
        {
            return "Umb.PropertyEditorUi.TextBox";
        }

        if (underlyingType == typeof(int) || underlyingType == typeof(long))
        {
            return "Umb.PropertyEditorUi.Integer";
        }

        if (underlyingType == typeof(bool))
        {
            return "Umb.PropertyEditorUi.Toggle";
        }

        if (underlyingType == typeof(decimal) || underlyingType == typeof(double) || underlyingType == typeof(float))
        {
            return "Umb.PropertyEditorUi.Decimal";
        }

        if (underlyingType == typeof(DateTime) || underlyingType == typeof(DateTimeOffset))
        {
            return "Umb.PropertyEditorUi.DatePicker";
        }

        return "Umb.PropertyEditorUi.TextBox";
    }

    private static IEnumerable<ValidationAttribute> InferValidationAttributes(PropertyInfo property)
    {
        var validationAttributes = property.GetCustomAttributes<ValidationAttribute>().ToList();

        // Non-nullable reference/value types get an implicit Required, unless already declared.
        // Value types are skipped — they always have a default value, so Required adds nothing.
        if (!IsNullable(property)
            && !property.PropertyType.IsValueType
            && validationAttributes.OfType<RequiredAttribute>().Any() is false)
        {
            validationAttributes.Add(new RequiredAttribute());
        }

        return validationAttributes;
    }

    private static bool IsNullable(PropertyInfo property)
    {
        if (Nullable.GetUnderlyingType(property.PropertyType) is not null)
        {
            return true;
        }

        if (property.PropertyType.IsValueType)
        {
            return false;
        }

        var nullability = new NullabilityInfoContext().Create(property);
        return nullability.WriteState == NullabilityState.Nullable;
    }

    /// <summary>
    /// Maps a group name to its localization key, as fields do: a name already starting with
    /// <c>#</c> is kept.
    /// </summary>
    /// <param name="group">The group name.</param>
    /// <returns>The group's label key.</returns>
    internal static string ToGroupKey(string group)
        => group.StartsWith('#') ? group : $"#ccFieldGroups_{ToCamelCase(group)}Label";

    private static string ToCamelCase(string value)
        => string.IsNullOrEmpty(value) ? value : char.ToLowerInvariant(value[0]) + value[1..];
}
