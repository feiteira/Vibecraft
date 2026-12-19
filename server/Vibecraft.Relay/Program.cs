using Vibecraft.Net.Protocol;
using Vibecraft.Net.Relay;

var port = NetConstants.DefaultRelayPort;
for (var i = 0; i < args.Length; i++)
{
    var arg = args[i];
    if (arg is "--help" or "-h")
    {
        Console.WriteLine("Usage: Vibecraft.Relay [--port <port>]");
        Console.WriteLine("Runs the Vibecraft relay/rendezvous server (TCP, default 27442).");
        return 0;
    }

    if (arg.StartsWith("--port=", StringComparison.Ordinal) &&
        int.TryParse(arg["--port=".Length..], out var eqPort))
    {
        port = eqPort;
    }
    else if (arg == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out var nextPort))
    {
        port = nextPort;
        i++;
    }
}

var server = new RelayServerCore(port);
server.Start();
Console.WriteLine($"vibecraft-relay: ok port={server.BoundPort}");

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
};

try
{
    await Task.Delay(Timeout.Infinite, shutdown.Token);
}
catch (OperationCanceledException)
{
    // Graceful shutdown.
}

await server.StopAsync();
return 0;
