namespace Umbraco.Community.ContentChecks.Core.Config;

/// <summary>
/// A validation rule a config field failed.
/// </summary>
/// <param name="FieldKey">The field's key (dotted for a criterion setting).</param>
/// <param name="FieldLabel">The field's readable label.</param>
/// <param name="Message">What is wrong.</param>
internal sealed record ContentCheckFieldError(string FieldKey, string FieldLabel, string Message);
