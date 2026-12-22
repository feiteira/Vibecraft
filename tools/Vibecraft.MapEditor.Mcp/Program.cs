using System.Globalization;
using System.Text;
using System.Text.Json;
using Vibecraft.Sim.Match;
using Vibecraft.Sim.Movement;

namespace Vibecraft.MapEditor.Mcp;

internal static class Program
{
    private static int Main(string[] args)
    {
        try
        {
            // Keep stdio JSON-RPC UTF-8 on every platform; Windows defaults to
            // the console code page when stdout is redirected.
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            try
            {
                Console.OutputEncoding = utf8;
            }
            catch (IOException)
            {
                // Some redirected/headless hosts do not expose a console encoding.
            }

            try
            {
                Console.InputEncoding = utf8;
            }
            catch (IOException)
            {
                // Some redirected/headless hosts do not expose a console encoding.
            }

            var options = Options.Parse(args);
            if (options.ShowHelp)
            {
                PrintUsage();
                return 0;
            }

            var dataRoot = ResolveDataRoot(options.DataRoot);
            var bridge = new BridgeClient();
            if (!string.IsNullOrWhiteSpace(options.BridgeEndpoint))
            {
                var (host, port) = ParseEndpoint(options.BridgeEndpoint!);
                bridge.Configure(host, port, options.BridgeToken);
                try
                {
                    bridge.Connect();
                    Console.Error.WriteLine(
                        $"vibecraft-map-editor-mcp: connected to editor bridge at {host}:{port}");
                }
                catch (Exception exception)
                {
                    // The live bridge is optional; stay headless if it is unavailable.
                    Console.Error.WriteLine(
                        $"vibecraft-map-editor-mcp: editor bridge unavailable ({exception.Message}); running headless");
                }
            }

            var registry = new McpToolRegistry(dataRoot, options.CustomMapsDir, bridge);
            var protocol = new McpProtocol(
                registry,
                Console.In,
                Console.Out,
                message => Console.Error.WriteLine($"vibecraft-map-editor-mcp: {message}"));
            var exitCode = protocol.Run();
            bridge.Dispose();
            return exitCode;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"error: {exception.Message}");
            return 2;
        }
    }

    private static (string Host, int Port) ParseEndpoint(string endpoint)
    {
        var trimmed = endpoint.Trim();
        var separator = trimmed.LastIndexOf(':');
        if (separator <= 0 || separator == trimmed.Length - 1)
        {
            throw new ArgumentException($"--bridge expects <host:port>, got '{endpoint}'.");
        }

        var host = trimmed[..separator].Trim().Trim('[', ']');
        var portText = trimmed[(separator + 1)..].Trim();
        if (string.IsNullOrWhiteSpace(host) ||
            !int.TryParse(portText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var port) ||
            port <= 0 ||
            port > 65535)
        {
            throw new ArgumentException($"--bridge expects <host:port>, got '{endpoint}'.");
        }

        return (host, port);
    }

    private static string ResolveDataRoot(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "data"),
            Path.Combine(Directory.GetCurrentDirectory(), "data")
        };
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        directory = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            candidates.Add(Path.Combine(directory.FullName, "data"));
            directory = directory.Parent;
        }

        foreach (var candidate in candidates)
        {
            if (File.Exists(Path.Combine(candidate, "terrain", "movement_classes.json")))
            {
                return Path.GetFullPath(candidate);
            }
        }

        throw new DirectoryNotFoundException("Could not locate the data directory. Pass --data <path>.");
    }

    private static void PrintUsage()
    {
        Console.WriteLine(
            "Vibecraft.MapEditor.Mcp - stdio MCP server for the headless map editor\n" +
            "\n" +
            "Usage:\n" +
            "  dotnet run --project tools/Vibecraft.MapEditor.Mcp -- [options]\n" +
            "\n" +
            "Options:\n" +
            "  --data <path>              Data root directory (default: discovered repo data/)\n" +
            "  --custom-maps-dir <path>   Custom map directory (default: <data>/maps/custom or VIBECRAFT_CUSTOM_MAPS_DIR)\n" +
            "  --bridge <host:port>       Optional live in-game Godot editor bridge endpoint\n" +
            "  --bridge-token <token>     Optional live editor bridge session token\n" +
            "  --help                     Show this help\n" +
            "\n" +
            "Transport: newline-delimited JSON-RPC 2.0 on stdin/stdout. Diagnostics go to stderr.");
    }

    private sealed class Options
    {
        public string? DataRoot { get; private set; }

        public string? CustomMapsDir { get; private set; }

        public string? BridgeEndpoint { get; private set; }

        public string? BridgeToken { get; private set; }

        public bool ShowHelp { get; private set; }

        public static Options Parse(string[] args)
        {
            var options = new Options();
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--data":
                        options.DataRoot = ReadValue(args, ref i, "--data");
                        break;
                    case "--custom-maps-dir":
                        options.CustomMapsDir = ReadValue(args, ref i, "--custom-maps-dir");
                        break;
                    case "--bridge":
                        options.BridgeEndpoint = ReadValue(args, ref i, "--bridge");
                        break;
                    case "--bridge-token":
                        options.BridgeToken = ReadValue(args, ref i, "--bridge-token");
                        break;
                    case "--help":
                    case "-h":
                        options.ShowHelp = true;
                        break;
                    default:
                        throw new ArgumentException($"Unknown argument '{args[i]}'.");
                }
            }

            return options;
        }

        private static string ReadValue(string[] args, ref int index, string name)
        {
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"{name} expects a value.");
            }

            index++;
            return args[index];
        }
    }
}
