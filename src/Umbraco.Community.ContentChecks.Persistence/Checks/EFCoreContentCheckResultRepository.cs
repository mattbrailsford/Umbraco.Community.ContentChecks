using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Persistence.EFCore.Scoping;
using Umbraco.Community.ContentChecks.Core.Checks;

namespace Umbraco.Community.ContentChecks.Persistence.Checks;

/// <summary>
/// EF Core implementation of <see cref="IContentCheckResultRepository"/>.
/// </summary>
internal sealed class EFCoreContentCheckResultRepository : IContentCheckResultRepository
{
    private const int MaxSaveAttempts = 12;
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;

    // One writer at a time per process, SQLite only (null elsewhere). Without it the workers'
    // read-then-write transactions deadlock each other until SQLite's busy timeout (30 s) runs out.
    private static readonly SemaphoreSlim _sqliteWriteGate = new(1, 1);

    private readonly IEFCoreScopeProvider<ContentChecksDbContext> _scopeProvider;
    private readonly bool _isSqlite;
    private readonly IContentCheckResultFactory _factory;

    /// <summary>
    /// Initializes a new instance of the <see cref="EFCoreContentCheckResultRepository"/> class.
    /// </summary>
    /// <param name="scopeProvider">The EF Core scope provider.</param>
    /// <param name="factory">Maps between domain models and entities.</param>
    /// <param name="connectionStrings">Used to tell which database provider the host runs on.</param>
    public EFCoreContentCheckResultRepository(
        IEFCoreScopeProvider<ContentChecksDbContext> scopeProvider,
        IContentCheckResultFactory factory,
        IOptionsMonitor<ConnectionStrings> connectionStrings)
    {
        _scopeProvider = scopeProvider;
        _factory = factory;
        _isSqlite = connectionStrings.CurrentValue.ProviderName is Constants.ProviderNames.SQLLite or "Microsoft.Data.SQLite";
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<ContentCheckStoredResult>> GetByContentKeyAsync(
        Guid contentKey, string? culture = null, string? segment = null, CancellationToken cancellationToken = default)
    {
        using IEFCoreScope<ContentChecksDbContext> scope = _scopeProvider.CreateScope();
        var entities = await scope.ExecuteWithContextAsync(async db => await db.Results
            .Where(r => r.ContentKey == contentKey && r.Culture == culture && r.Segment == segment)
            .ToListAsync(cancellationToken));
        scope.Complete();
        return entities.Select(_factory.BuildDomain).ToList();
    }

    /// <inheritdoc />
    /// <remarks>
    /// SQLite allows one writer at a time, and a transaction that reads first then writes (this
    /// one) can't wait for a competing writer: SQLite refuses the upgrade at once with BUSY or
    /// LOCKED, whatever the busy timeout says. Several run workers saving at once, or one racing
    /// Umbraco's own writes, therefore hit it. The whole replace is safe to repeat, so a busy
    /// failure retries it in a fresh scope after a short, growing pause, and on SQLite our own saves
    /// also take turns in this process so they stop blocking each other. Other providers neither
    /// wait nor retry, so their behaviour is unchanged.
    /// </remarks>
    public async Task ReplaceForContentAsync(
        Guid contentKey,
        string? culture,
        string? segment,
        IReadOnlyList<ContentCheckStoredResult> results,
        CancellationToken cancellationToken = default)
    {
        await WriteWithRetryAsync(
            () => ReplaceForContentOnceAsync(contentKey, culture, segment, results, cancellationToken),
            cancellationToken);
    }

    /// <inheritdoc />
    public Task DeleteByCultureAsync(string culture, CancellationToken cancellationToken = default)
        => WriteWithRetryAsync(() => DeleteByCultureOnceAsync(culture, cancellationToken), cancellationToken);

    /// <inheritdoc />
    public Task DeleteByContentKeysAsync(IReadOnlyCollection<Guid> contentKeys, CancellationToken cancellationToken = default)
        => WriteWithRetryAsync(() => DeleteByContentKeysOnceAsync(contentKeys, cancellationToken), cancellationToken);

    private async Task WriteWithRetryAsync(Func<Task> write, CancellationToken cancellationToken)
    {
        if (_isSqlite)
        {
            await _sqliteWriteGate.WaitAsync(cancellationToken);
        }

        try
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    await write();
                    return;
                }
                catch (Exception ex) when (attempt < MaxSaveAttempts && IsSqliteBusyOrLocked(ex))
                {
                    var pause = TimeSpan.FromMilliseconds((100 * attempt) + Random.Shared.Next(0, 100));
                    await Task.Delay(pause, cancellationToken);
                }
            }
        }
        finally
        {
            if (_isSqlite)
            {
                _sqliteWriteGate.Release();
            }
        }
    }

    private static bool IsSqliteBusyOrLocked(Exception? ex)
    {
        for (; ex is not null; ex = ex.InnerException)
        {
            if (ex is SqliteException { SqliteErrorCode: SqliteBusy or SqliteLocked })
            {
                return true;
            }
        }

        return false;
    }

    private async Task ReplaceForContentOnceAsync(
        Guid contentKey,
        string? culture,
        string? segment,
        IReadOnlyList<ContentCheckStoredResult> results,
        CancellationToken cancellationToken)
    {
        using IEFCoreScope<ContentChecksDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            var existing = await db.Results
                .Where(r => r.ContentKey == contentKey && r.Culture == culture && r.Segment == segment)
                .ToListAsync(cancellationToken);
            db.Results.RemoveRange(existing);

            db.Results.AddRange(results.Select(_factory.BuildEntity));

            await db.SaveChangesAsync(cancellationToken);
            return true;
        });

        scope.Complete();
    }

    private async Task DeleteByCultureOnceAsync(string culture, CancellationToken cancellationToken)
    {
        using IEFCoreScope<ContentChecksDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.Results.Where(r => r.Culture == culture).ExecuteDeleteAsync(cancellationToken);
            return true;
        });

        scope.Complete();
    }

    private async Task DeleteByContentKeysOnceAsync(IReadOnlyCollection<Guid> contentKeys, CancellationToken cancellationToken)
    {
        using IEFCoreScope<ContentChecksDbContext> scope = _scopeProvider.CreateScope();

        await scope.ExecuteWithContextAsync(async db =>
        {
            await db.Results.Where(r => contentKeys.Contains(r.ContentKey)).ExecuteDeleteAsync(cancellationToken);
            return true;
        });

        scope.Complete();
    }
}
