namespace Umbraco.Community.ContentChecks.AI.Tools;

/// <summary>
/// The plain refusal a content-check tool returns when the calling user may not use it.
/// </summary>
/// <param name="Success">Always <c>false</c>; lets an agent branch on the same field a success result carries.</param>
/// <param name="Message">Why the call was refused.</param>
public record ContentCheckToolRefusal(bool Success, string Message);
