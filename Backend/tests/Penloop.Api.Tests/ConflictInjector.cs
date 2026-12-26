using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Penloop.Domain.Scans;

namespace Penloop.Api.Tests;

/// <summary>
/// Simulates a worker saving a scan between the moment the API loaded it and the moment the API
/// saves it. When armed, the next SaveChanges that modifies a scan first touches that scan's row on
/// another connection, so its row version changes and EF throws DbUpdateConcurrencyException.
/// </summary>
public sealed class ConflictInjector : SaveChangesInterceptor
{
    private int _remaining;

    public int Injected { get; private set; }

    public void Arm(int times = 1)
    {
        _remaining = times;
        Injected = 0;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (_remaining > 0 && eventData.Context is { } context)
        {
            var scan = context.ChangeTracker.Entries<Scan>().FirstOrDefault(e => e.State == EntityState.Modified);
            if (scan is not null)
            {
                _remaining--;
                Injected++;
                await using var connection = new SqlConnection(context.Database.GetConnectionString());
                await connection.OpenAsync(cancellationToken);
                await using var command = new SqlCommand("UPDATE scans SET LastProgressAt = LastProgressAt WHERE Id = @id", connection);
                command.Parameters.AddWithValue("@id", scan.Entity.Id);
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
