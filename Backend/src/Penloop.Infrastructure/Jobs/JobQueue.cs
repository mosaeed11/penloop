using System.Linq.Expressions;
using Hangfire;
using Microsoft.Extensions.DependencyInjection;

namespace Penloop.Infrastructure.Jobs;

/// <summary>Work that should not run inside the HTTP request (PDF generation, notifications).</summary>
public interface IJobQueue
{
    void Enqueue<T>(Expression<Func<T, Task>> job) where T : notnull;
}

/// <summary>Production: Hangfire stores the job in SQL Server and retries it if it fails.</summary>
public sealed class HangfireJobQueue(IBackgroundJobClient client) : IJobQueue
{
    public void Enqueue<T>(Expression<Func<T, Task>> job) where T : notnull => client.Enqueue(job);
}

/// <summary>
/// Tests: runs the job right away in its own scope, so a test can check the result
/// without waiting for a background server.
/// </summary>
public sealed class InlineJobQueue(IServiceScopeFactory scopes) : IJobQueue
{
    public void Enqueue<T>(Expression<Func<T, Task>> job) where T : notnull
    {
        using var scope = scopes.CreateScope();
        var target = scope.ServiceProvider.GetRequiredService<T>();
        job.Compile()(target).GetAwaiter().GetResult();
    }
}
