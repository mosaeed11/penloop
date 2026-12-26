using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Penloop.Domain.Accounts;
using Penloop.Infrastructure.Common;

namespace Penloop.Infrastructure.Persistence;

/// <summary>
/// Sessions are revoked in many places. Rather than each of them remembering to close realtime
/// connections, this watches every save: a session whose RevokedAt was just set is reported once
/// the save succeeded.
/// </summary>
public sealed class SessionRevocationInterceptor(ISessionSignOut signOut) : SaveChangesInterceptor
{
    private readonly AsyncLocal<List<Guid>?> _pending = new();

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Collect(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
    {
        Collect(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        Flush();
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken ct = default)
    {
        Flush();
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _pending.Value = null;

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken ct = default)
    {
        _pending.Value = null;
        return Task.CompletedTask;
    }

    private void Collect(DbContext? context)
    {
        if (context is null)
        {
            return;
        }
        var ended = context.ChangeTracker.Entries<UserSession>()
            .Where(e => e.State == EntityState.Modified
                        && e.Property(s => s.RevokedAt).IsModified
                        && e.Property(s => s.RevokedAt).OriginalValue is null
                        && e.Entity.RevokedAt is not null)
            .Select(e => e.Entity.Id)
            .ToList();
        _pending.Value = ended.Count > 0 ? ended : null;
    }

    private void Flush()
    {
        if (_pending.Value is { Count: > 0 } ended)
        {
            _pending.Value = null;
            signOut.SessionsEnded(ended);
        }
    }
}

/// <summary>Used where nothing realtime runs (tools, tests that don't care).</summary>
public sealed class NoRealtimeSessions : ISessionSignOut
{
    public void SessionsEnded(IReadOnlyCollection<Guid> sessionIds) { }
}
