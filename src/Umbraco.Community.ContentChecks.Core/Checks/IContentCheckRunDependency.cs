namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Implemented by a check whose result depends on the other checks in its run, so a cached result
/// is only reused when those dependencies are the same.
/// </summary>
internal interface IContentCheckRunDependency
{
    /// <summary>
    /// Describes what the check takes from the other checks in the run.
    /// </summary>
    /// <param name="runChecks">Every check in the run.</param>
    /// <returns>A key that is equal for two runs exactly when the check would treat them the same.</returns>
    string GetRunDependencyKey(IReadOnlyList<ResolvedContentCheck> runChecks);
}
