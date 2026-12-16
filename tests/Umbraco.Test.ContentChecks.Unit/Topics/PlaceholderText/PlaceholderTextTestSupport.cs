using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.Cms.Core.Services;
using Umbraco.Community.ContentChecks.Core.Checks;
using Umbraco.Community.ContentChecks.Core.Config;
using Umbraco.Community.ContentChecks.Core.Criteria;
using Umbraco.Community.ContentChecks.Core.Fields;
using Umbraco.Community.ContentChecks.Core.PhraseLists;
using Umbraco.Community.ContentChecks.Core.Policies.Elements;
using Umbraco.Community.ContentChecks.Core.Topics.PlaceholderText;
using Umbraco.Community.ContentChecks.Tests.Unit.Policies;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Topics.PlaceholderText;

/// <summary>
/// Runs the Placeholder text check over an in-memory page, with the built-in phrase lists.
/// </summary>
internal static class PlaceholderTextTestSupport
{
    public const string TextBox = "Umbraco.TextBox";
    public const string TextArea = "Umbraco.TextArea";
    public const string RichText = "Umbraco.RichText";
    public const string BlockList = "Umbraco.BlockList";

    public static ContentCheckCriterionResult Criterion(ContentCheckResult result, string alias)
        => result.Criteria!.Single(c => c.Alias == alias);

    public static async Task<ContentCheckResult> Run(
        InMemoryContentCheckSnapshot snapshot,
        string? culture = null,
        params IContentCheckElementSource[] sources)
    {
        var check = new PlaceholderTextCheck(
            new FakeInfrastructure(),
            new ContentCheckCriterionCollection(() => [new NoPlaceholderCriterion()]),
            new ContentCheckPhraseLists(
                Options.Create(new ContentCheckPhraseListOptions { Path = "no-such-folder" }),
                Mock.Of<IHostEnvironment>(h => h.ContentRootPath == Path.GetTempPath()),
                Mock.Of<ILanguageService>(),
                NullLogger<ContentCheckPhraseLists>.Instance),
            new ContentCheckFieldReader(new ContentCheckElementSourceCollection(() => sources)),
            Mock.Of<IContentTypeService>(),
            Mock.Of<ILanguageService>(),
            NullLogger<PlaceholderTextCheck>.Instance);

        return await check.EvaluateAsync(
            new ContentCheckContext { Content = snapshot, Culture = culture },
            new ContentCheckConfig(),
            CancellationToken.None);
    }

    public static InMemoryContentCheckSnapshot Page(string alias, string editor, object value)
        => new InMemoryContentCheckSnapshot(Guid.NewGuid(), "page").SetValue(alias, value).SetPropertyEditorAlias(alias, editor);

    private sealed class FakeInfrastructure : IContentCheckInfrastructure
    {
        public IContentCheckConfigSchemaBuilder SchemaBuilder { get; } = new ContentCheckConfigSchemaBuilder();

        public IContentCheckConfigResolver ConfigResolver { get; } = new ContentCheckConfigResolver();
    }
}
