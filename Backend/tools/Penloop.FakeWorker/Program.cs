namespace Penloop.FakeWorker;

/// <summary>
/// Usage: set DNC_WORKER_KEY to a key from the admin panel, then
/// dotnet run --project tools/Penloop.FakeWorker [http://localhost:5129]
/// </summary>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        var address = new Uri(args.Length > 0 ? args[0] : "http://localhost:5129");
        if (!address.IsLoopback)
        {
            // its findings are invented; they must never reach a client's report
            Console.Error.WriteLine("The fake worker only talks to an API on this machine.");
            return 1;
        }

        var key = Environment.GetEnvironmentVariable("DNC_WORKER_KEY");
        if (string.IsNullOrWhiteSpace(key))
        {
            Console.Error.WriteLine("Set DNC_WORKER_KEY to a worker key (admin panel: POST /api/v1/admin/workers).");
            return 1;
        }

        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        using var client = new HttpClient { BaseAddress = address };
        client.DefaultRequestHeaders.Add("X-Worker-Key", key);
        var worker = new FakeScanWorker(client, stepDelay: TimeSpan.FromSeconds(3), Console.WriteLine);

        Console.WriteLine($"Waiting for scans from {address}. Ctrl+C stops.");
        try
        {
            while (await worker.HeartbeatAsync(null, stop.Token))
            {
                if (await worker.RunNextAsync(stop.Token) is null)
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), stop.Token);
                }
            }
            Console.WriteLine("The admin panel asked this worker to stop.");
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
        }
        catch (HttpRequestException ex)
        {
            Console.Error.WriteLine($"The API is not answering or refused the key: {ex.Message}");
            return 1;
        }
        return 0;
    }
}
