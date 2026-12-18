using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Policies;

internal static class PolicyValidatorFactory
{
    public static ContentCheckPolicyValidator Empty() => Create([], []);

    public static ContentCheckPolicyValidator Create(IContentCheck[] checks, IContentCheckCriterion[] criteria)
        => new(
            new ContentCheckCollection(() => checks),
            new ContentCheckCriterionCollection(() => criteria),
            new ContentCheckConfigSchemaBuilder());
}
