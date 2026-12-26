using System.Net;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Penloop.Api.Features.Scans;

namespace Penloop.Api.Tests;

[Collection(ApiCollection.Name)]
public sealed class RealtimeTests(ApiFactory factory)
{
    [Fact]
    public async Task Signing_out_closes_the_live_updates_connection()
    {
        var owner = await factory.NewClientAsync();
        var token = owner.Client.DefaultRequestHeaders.Authorization!.Parameter!;

        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(owner.Client.BaseAddress!, ScansHub.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.Closed += _ => { closed.TrySetResult(); return Task.CompletedTask; };

        await hub.StartAsync();
        Assert.Equal(HubConnectionState.Connected, hub.State);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.Client.PostAsync("/api/v1/auth/logout", null)).StatusCode);

        var finished = await Task.WhenAny(closed.Task, Task.Delay(TimeSpan.FromSeconds(15)));
        Assert.Same(closed.Task, finished);
    }
}
