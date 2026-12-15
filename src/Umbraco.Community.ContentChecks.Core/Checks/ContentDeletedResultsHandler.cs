using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;

namespace Umbraco.Community.ContentChecks.Core.Checks;

/// <summary>
/// Clears the stored results of a document once it is deleted for good (including when the recycle
/// bin is emptied), so they don't pile up as orphans. Moving to the recycle bin keeps them.
/// </summary>
internal sealed class ContentDeletedResultsHandler : INotificationAsyncHandler<ContentDeletedNotification>
{
    private readonly IContentCheckResultMaintenance _results;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentDeletedResultsHandler"/> class.
    /// </summary>
    /// <param name="results">Clears results by content, which the public result service doesn't offer.</param>
    public ContentDeletedResultsHandler(IContentCheckResultMaintenance results)
    {
        _results = results;
    }

    /// <inheritdoc />
    // The CMS publishes one notification per deleted document, so emptying the bin is one small delete per item.
    public Task HandleAsync(ContentDeletedNotification notification, CancellationToken cancellationToken)
        => _results.DeleteByContentKeysAsync([.. notification.DeletedEntities.Select(c => c.Key)], cancellationToken);
}
