using Moq;
using NUnit.Framework;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Tests.Unit.Checks;

[TestFixture]
public class LanguageDeletedResultsHandlerTests
{
    private static readonly Guid _contentKey = Guid.NewGuid();
    private InMemoryContentCheckResultRepository _repository = null!;
    private ContentCheckResultService _service = null!;

    [SetUp]
    public async Task StoreResultsForTwoLanguages()
    {
        _repository = new InMemoryContentCheckResultRepository();
        _service = new ContentCheckResultService(_repository);
        await _service.ReplaceForContentAsync(_contentKey, "en-US", null, [Stored("en-US")]);
        await _service.ReplaceForContentAsync(_contentKey, "da-DK", null, [Stored("da-DK")]);
    }

    [Test]
    public async Task DeletingALanguage_ClearsItsStoredResults()
    {
        await Handle("da-DK");

        Assert.That(await _service.GetByContentKeyAsync(_contentKey, "da-DK"), Is.Empty);
    }

    [Test]
    public async Task DeletingALanguage_KeepsOtherLanguagesResults()
    {
        await Handle("da-DK");

        Assert.That(await _service.GetByContentKeyAsync(_contentKey, "en-US"), Has.Count.EqualTo(1));
    }

    private static ContentCheckStoredResult Stored(string culture) => new()
    {
        ContentKey = _contentKey,
        Culture = culture,
        Path = [],
        CheckTypeAlias = "test",
        CheckKey = Guid.NewGuid(),
        Result = new ContentCheckResult { Status = ContentCheckStatus.Pass, Message = "ok" },
        RanAtUtc = DateTime.UtcNow,
    };

    private Task Handle(string isoCode)
    {
        var language = new Mock<ILanguage>();
        language.SetupGet(l => l.IsoCode).Returns(isoCode);
        return new LanguageDeletedResultsHandler(_service)
            .HandleAsync(new LanguageDeletedNotification(language.Object, new EventMessages()), CancellationToken.None);
    }
}
