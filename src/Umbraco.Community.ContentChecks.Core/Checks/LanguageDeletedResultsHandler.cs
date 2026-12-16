using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Clears the stored results for a language when it is deleted, so a later language reusing the
/// same ISO code doesn't start with another language's old results.
/// </summary>
internal sealed class LanguageDeletedResultsHandler : INotificationAsyncHandler<LanguageDeletedNotification>
{
    private readonly IContentCheckResultMaintenance _results;

    /// <summary>
    /// Initializes a new instance of the <see cref="LanguageDeletedResultsHandler"/> class.
    /// </summary>
    /// <param name="results">Clears results by language, which the public result service doesn't offer.</param>
    public LanguageDeletedResultsHandler(IContentCheckResultMaintenance results)
    {
        _results = results;
    }

    /// <inheritdoc />
    public async Task HandleAsync(LanguageDeletedNotification notification, CancellationToken cancellationToken)
    {
        foreach (var language in notification.DeletedEntities)
        {
            await _results.DeleteByCultureAsync(language.IsoCode, cancellationToken);
        }
    }
}
