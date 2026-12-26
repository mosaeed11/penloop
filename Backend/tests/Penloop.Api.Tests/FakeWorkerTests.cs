using Penloop.Api.Features.Admin;
using Penloop.Domain.Scans;
using Penloop.FakeWorker;
using Penloop.Infrastructure.Common;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class FakeWorkerTests(ApiFactory factory)
{
    [Fact]
    public async Task Fake_worker_takes_a_scan_from_the_queue_to_a_completed_result()
    {
        var owner = await factory.NewClientAsync();
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var connection = await TestWorker.RegisterAsync(factory);
        var worker = new FakeScanWorker(connection.Client, TimeSpan.Zero, _ => { });

        Assert.True(await worker.HeartbeatAsync(null, CancellationToken.None));
        // the queue is shared, so scans left by other tests may come out first
        for (var i = 0; i < 100 && await worker.RunNextAsync(CancellationToken.None) is { } done && done != scan.Id; i++)
        {
        }

        Assert.Equal(ScanStatus.Completed, (await owner.GetScanAsync(scan.Id)).Status);
    }

    [Fact]
    public async Task A_restart_asked_for_during_a_scan_happens_after_it()
    {
        var owner = await factory.NewClientAsync();
        var admin = await factory.NewPlatformUserAsync(PlatformRoles.PlatformAdmin);
        var project = await owner.NewScannableProjectAsync(factory);
        var scan = await owner.StartScanAsync(project.Id);
        var connection = await TestWorker.RegisterAsync(factory);
        var worker = new FakeScanWorker(connection.Client, TimeSpan.Zero, _ => { });
        Assert.True(await worker.HeartbeatAsync(null, CancellationToken.None));

        // the next heartbeat is the one inside the scan
        var asked = await admin.Client.PostJsonAsync($"/api/v1/admin/workers/{connection.Id}/actions", new WorkerActionRequest(WorkerAction.RestartWorker, "update"));
        Assert.True(asked.IsSuccessStatusCode);
        for (var i = 0; i < 100 && await worker.RunNextAsync(CancellationToken.None) is { } done && done != scan.Id; i++)
        {
        }

        Assert.Equal(ScanStatus.Completed, (await owner.GetScanAsync(scan.Id)).Status);
        Assert.False(await worker.HeartbeatAsync(null, CancellationToken.None));
    }
}
