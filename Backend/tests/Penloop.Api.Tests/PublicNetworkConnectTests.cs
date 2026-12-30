using Penloop.Infrastructure.Services;

namespace Penloop.Api.Tests;

public class PublicNetworkConnectTests
{
    [Fact]
    public async Task The_scanner_refuses_to_connect_to_this_machine()
    {
        using var http = new HttpClient(new SocketsHttpHandler { ConnectCallback = PublicNetwork.ConnectAsync, UseProxy = false });
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => http.GetAsync("http://localhost:1/"));
        Assert.Contains("public address", error.ToString());
    }
}
