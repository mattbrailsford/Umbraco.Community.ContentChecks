using Umbraco.Cms.Core.Events;

namespace Umbraco.Community.ContentChecks.Core.Policies;

/// <summary>
/// Default implementation of <see cref="IContentCheckPolicyService"/>. Repository access pattern:
/// nothing outside this service touches <see cref="IContentCheckPolicyRepository"/> directly, so
/// nothing outside this service is a second place the CRUD notifications could fire from.
/// </summary>
internal sealed class ContentCheckPolicyService : IContentCheckPolicyService
{
    private readonly IContentCheckPolicyRepository _repository;
    private readonly IEventAggregator _eventAggregator;
    private readonly ContentCheckPolicyValidator _validator;

    /// <summary>
    /// Initializes a new instance of the <see cref="ContentCheckPolicyService"/> class.
    /// </summary>
    /// <param name="repository">The policy/folder repository.</param>
    /// <param name="eventAggregator">Publishes the CRUD notifications.</param>
    /// <param name="validator">Checks the policy's check configs before a save.</param>
    public ContentCheckPolicyService(IContentCheckPolicyRepository repository, IEventAggregator eventAggregator, ContentCheckPolicyValidator validator)
    {
        _repository = repository;
        _eventAggregator = eventAggregator;
        _validator = validator;
    }

    /// <inheritdoc />
    public Task<ContentCheckPolicy?> GetPolicyAsync(Guid key, CancellationToken cancellationToken = default)
        => _repository.GetByKeyAsync(key, cancellationToken);

    /// <inheritdoc />
    public Task<ContentCheckPolicy?> GetPolicyByAliasAsync(string alias, CancellationToken cancellationToken = default)
        => _repository.GetByAliasAsync(alias, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentCheckPolicy>> GetAllPoliciesAsync(CancellationToken cancellationToken = default)
        => _repository.GetAllAsync(cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentCheckPolicy>> GetPoliciesByContentTypeKeysAsync(IReadOnlyCollection<Guid> contentTypeKeys, CancellationToken cancellationToken = default)
        => _repository.GetByContentTypeKeysAsync(contentTypeKeys, cancellationToken);

    /// <inheritdoc />
    public async Task<ContentCheckPolicy> SavePolicyAsync(ContentCheckPolicy policy, CancellationToken cancellationToken = default)
    {
        var validationErrors = _validator.Validate(policy);
        if (validationErrors.Count > 0)
        {
            throw new ContentCheckPolicyValidationException(validationErrors);
        }

        var existingByAlias = await _repository.GetByAliasAsync(policy.Alias, cancellationToken);
        if (existingByAlias is not null && existingByAlias.Key != policy.Key)
        {
            throw new InvalidOperationException($"A policy with alias '{policy.Alias}' already exists.");
        }

        var messages = new EventMessages();
        var savingNotification = new ContentCheckPolicySavingNotification(policy, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new InvalidOperationException($"Save of policy '{policy.Alias}' was cancelled.");
        }

        var saved = await _repository.SaveAsync(policy, cancellationToken);

        var savedNotification = new ContentCheckPolicySavedNotification(saved, messages)
        {
            State = savingNotification.State,
        };
        await _eventAggregator.PublishAsync(savedNotification, cancellationToken);

        return saved;
    }

    /// <inheritdoc />
    public async Task<bool> DeletePolicyAsync(Guid key, CancellationToken cancellationToken = default)
    {
        var messages = new EventMessages();
        var deletingNotification = new ContentCheckPolicyDeletingNotification(key, messages);
        await _eventAggregator.PublishAsync(deletingNotification, cancellationToken);
        if (deletingNotification.Cancel)
        {
            return false;
        }

        var deleted = await _repository.DeleteAsync(key, cancellationToken);
        if (!deleted)
        {
            return false;
        }

        var deletedNotification = new ContentCheckPolicyDeletedNotification(key, messages)
        {
            State = deletingNotification.State,
        };
        await _eventAggregator.PublishAsync(deletedNotification, cancellationToken);

        return true;
    }

    /// <inheritdoc />
    public Task<ContentCheckPolicyFolder?> GetFolderAsync(Guid key, CancellationToken cancellationToken = default)
        => _repository.GetFolderByKeyAsync(key, cancellationToken);

    /// <inheritdoc />
    public Task<IReadOnlyList<ContentCheckPolicyFolder>> GetAllFoldersAsync(CancellationToken cancellationToken = default)
        => _repository.GetAllFoldersAsync(cancellationToken);

    /// <inheritdoc />
    public async Task<ContentCheckPolicyFolder> SaveFolderAsync(ContentCheckPolicyFolder folder, CancellationToken cancellationToken = default)
    {
        var messages = new EventMessages();
        var savingNotification = new ContentCheckPolicyFolderSavingNotification(folder, messages);
        await _eventAggregator.PublishAsync(savingNotification, cancellationToken);
        if (savingNotification.Cancel)
        {
            throw new InvalidOperationException($"Save of folder '{folder.Name}' was cancelled.");
        }

        var saved = await _repository.SaveFolderAsync(folder, cancellationToken);

        var savedNotification = new ContentCheckPolicyFolderSavedNotification(saved, messages)
        {
            State = savingNotification.State,
        };
        await _eventAggregator.PublishAsync(savedNotification, cancellationToken);

        return saved;
    }

    /// <inheritdoc />
    public async Task<bool> FolderHasChildrenAsync(Guid key, CancellationToken cancellationToken = default)
        => await _repository.PolicyExistsInFolderAsync(key, cancellationToken)
            || await _repository.FolderExistsInFolderAsync(key, cancellationToken);

    /// <inheritdoc />
    public async Task<bool> DeleteFolderAsync(Guid key, CancellationToken cancellationToken = default)
    {
        if (await FolderHasChildrenAsync(key, cancellationToken))
        {
            throw new InvalidOperationException("Cannot delete a folder that still contains policies or subfolders. Empty it first.");
        }

        var messages = new EventMessages();
        var deletingNotification = new ContentCheckPolicyFolderDeletingNotification(key, messages);
        await _eventAggregator.PublishAsync(deletingNotification, cancellationToken);
        if (deletingNotification.Cancel)
        {
            return false;
        }

        var deleted = await _repository.DeleteFolderAsync(key, cancellationToken);
        if (!deleted)
        {
            return false;
        }

        var deletedNotification = new ContentCheckPolicyFolderDeletedNotification(key, messages)
        {
            State = deletingNotification.State,
        };
        await _eventAggregator.PublishAsync(deletedNotification, cancellationToken);

        return true;
    }
}
