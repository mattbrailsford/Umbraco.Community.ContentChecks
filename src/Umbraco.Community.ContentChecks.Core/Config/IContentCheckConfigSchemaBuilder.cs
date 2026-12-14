namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// Builds a <see cref="ContentCheckConfigSchema"/> from a check's configuration type by
/// reflecting over its <see cref="ContentCheckFieldAttribute"/>-decorated properties.
/// </summary>
public interface IContentCheckConfigSchemaBuilder
{
    /// <summary>
    /// Builds a schema for the specified configuration type.
    /// </summary>
    /// <typeparam name="TConfig">The configuration type to build a schema for.</typeparam>
    /// <param name="checkTypeAlias">The alias of the check type the schema belongs to.</param>
    /// <returns>The built schema.</returns>
    ContentCheckConfigSchema BuildForType<TConfig>(string checkTypeAlias)
        where TConfig : class;

    /// <summary>
    /// Builds a schema for the specified configuration type.
    /// </summary>
    /// <param name="configType">The configuration type to build a schema for.</param>
    /// <param name="checkTypeAlias">The alias of the check type the schema belongs to.</param>
    /// <returns>The built schema.</returns>
    ContentCheckConfigSchema BuildForType(Type configType, string checkTypeAlias);
}
