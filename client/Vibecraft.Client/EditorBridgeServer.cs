using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Vibecraft.MapEditor.Mcp;
using Vibecraft.Sim.Editor;

namespace Vibecraft.Client;

/// <summary>
/// Loopback TCP JSON-RPC 2.0 server enabling headless MCP clients to drive the
/// live in-game Map Editor. The listener binds strictly to 127.0.0.1, requires a
/// per-session random 256-bit token, and marshals every request onto Godot's main
/// thread through <see cref="DrainQueue"/>.
/// </summary>
public sealed class EditorBridgeServer : IDisposable
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 47710;
    private const int MaxLineLength = 2 * 1024 * 1024;

    private sealed class BridgeRequest
    {
        public required string Line { get; init; }

        public TaskCompletionSource<string?> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private readonly string _dataRoot;
    private readonly string _customMapsDir;
    private readonly int _requestedPort;
    private readonly MapEditorSession _session;
    private readonly ConcurrentQueue<BridgeRequest> _queue = new();
    private readonly List<string> _discoveryFiles = new();
    private readonly object _sync = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false
    };

    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private Thread? _acceptThread;
    private McpToolRegistry? _registry;
    private bool _running;
    private bool _disposed;

    public EditorBridgeServer(
        string dataRoot,
        string customMapsDir,
        int port = DefaultPort,
        MapEditorSession? session = null,
        string? token = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(customMapsDir);
        _dataRoot = Path.GetFullPath(dataRoot);
        _customMapsDir = Path.GetFullPath(customMapsDir);
        _requestedPort = port < 0 ? DefaultPort : port;
        _session = session ?? new MapEditorSession();
        if (string.IsNullOrWhiteSpace(token))
        {
            Span<byte> bytes = stackalloc byte[32];
            RandomNumberGenerator.Fill(bytes);
            Token = Convert.ToHexString(bytes).ToLowerInvariant();
        }
        else
        {
            Token = token.Trim();
        }
    }

    public string Host => DefaultHost;

    public int Port { get; private set; }

    public string Token { get; }

    public bool IsRunning => _running;

    public MapEditorSession Session => _session;

    public IReadOnlyList<string> DiscoveryFiles => _discoveryFiles;

    /// <summary>Optional main-thread handler for 'editor/control' actions.</summary>
    public Func<string, JsonElement, JsonNode?>? ControlHandler { get; set; }

    public void Start()
    {
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_running)
            {
                return;
            }

            _registry = new McpToolRegistry(_dataRoot, _customMapsDir, bridge: null, session: _session);
            var listener = new TcpListener(IPAddress.Loopback, _requestedPort);
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Start();
            _listener = listener;
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _cts = new CancellationTokenSource();
            _running = true;
            WriteDiscoveryFiles();
            _acceptThread = new Thread(() => AcceptLoop(listener, _cts.Token))
            {
                IsBackground = true,
                Name = "VibecraftEditorBridge"
            };
            _acceptThread.Start();
        }
    }

    /// <summary>
    /// Drains queued bridge requests on the Godot main thread. The optional callback is
    /// invoked after every tools/call with the tool name and whether it returned an error.
    /// Returns the number of processed requests.
    /// </summary>
    public int DrainQueue(Action<string, bool>? onToolCall = null)
    {
        var processed = 0;
        while (_queue.TryDequeue(out var request))
        {
            string? response = null;
            try
            {
                response = HandleLine(request.Line, onToolCall);
            }
            catch (Exception exception)
            {
                response = BuildErrorResponse(null, -32603, $"Internal bridge error: {exception.Message}");
            }
            finally
            {
                request.Completion.TrySetResult(response);
            }

            processed++;
        }

        return processed;
    }

    public void Stop()
    {
        lock (_sync)
        {
            if (!_running && _listener is null)
            {
                RemoveDiscoveryFiles();
                return;
            }

            _running = false;
            try
            {
                _cts?.Cancel();
            }
            catch
            {
                // Ignore cancellation shutdown races.
            }

            try
            {
                _listener?.Stop();
            }
            catch
            {
                // Ignore listener shutdown races.
            }

            _listener = null;
            var thread = _acceptThread;
            _acceptThread = null;
            if (thread is not null && thread.IsAlive && thread != Thread.CurrentThread)
            {
                try
                {
                    thread.Join(500);
                }
                catch
                {
                    // Ignore join races during shutdown.
                }
            }

            _cts?.Dispose();
            _cts = null;
            _registry = null;
            while (_queue.TryDequeue(out var pending))
            {
                pending.Completion.TrySetResult(BuildErrorResponse(null, -32000, "Editor bridge stopped."));
            }

            RemoveDiscoveryFiles();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
    }

    private void AcceptLoop(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = listener.AcceptTcpClient();
            }
            catch
            {
                break;
            }

            var thread = new Thread(() => HandleClient(client, cancellationToken))
            {
                IsBackground = true,
                Name = "VibecraftEditorBridgeClient"
            };
            thread.Start();
        }
    }

    private void HandleClient(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                using var stream = client.GetStream();
                using var reader = new StreamReader(
                    stream,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    detectEncodingFromByteOrderMarks: false,
                    bufferSize: 4096,
                    leaveOpen: true);
                using var writer = new StreamWriter(
                    stream,
                    new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                    bufferSize: 4096,
                    leaveOpen: true)
                {
                    AutoFlush = true,
                    NewLine = "\n"
                };

                while (!cancellationToken.IsCancellationRequested)
                {
                    var line = ReadBoundedLine(reader, MaxLineLength, out var tooLong);
                    if (tooLong)
                    {
                        writer.WriteLine(BuildErrorResponse(null, -32600, "Invalid Request: line exceeds 2 MiB limit."));
                        break;
                    }

                    if (line is null)
                    {
                        break;
                    }

                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    var request = new BridgeRequest { Line = line };
                    _queue.Enqueue(request);
                    var response = request.Completion.Task.WaitAsync(cancellationToken).GetAwaiter().GetResult();
                    if (response is not null)
                    {
                        writer.WriteLine(response);
                    }
                }
            }
            catch
            {
                // Disconnected clients are expected during editor shutdown.
            }
        }
    }

    private string? HandleLine(string line, Action<string, bool>? onToolCall)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException exception)
        {
            return BuildErrorResponse(null, -32700, $"Parse error: {exception.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return BuildErrorResponse(null, -32600, "Invalid Request: root must be an object.");
            }

            JsonNode? id = root.TryGetProperty("id", out var idElement)
                ? JsonNode.Parse(idElement.GetRawText())
                : null;
            if (!root.TryGetProperty("method", out var methodElement) ||
                methodElement.ValueKind != JsonValueKind.String)
            {
                return BuildErrorResponse(id, -32600, "Invalid Request: missing 'method'.");
            }

            var method = methodElement.GetString() ?? string.Empty;
            if (!root.TryGetProperty("params", out var parameters) ||
                parameters.ValueKind != JsonValueKind.Object)
            {
                return BuildErrorResponse(id, -32001, "Invalid or missing editor bridge token.");
            }

            var token = parameters.TryGetProperty("token", out var tokenElement) &&
                        tokenElement.ValueKind == JsonValueKind.String
                ? tokenElement.GetString()
                : null;
            if (!TokenMatches(token))
            {
                return BuildErrorResponse(id, -32001, "Invalid or missing editor bridge token.");
            }

            try
            {
                JsonNode? result = method switch
                {
                    "tools/call" => HandleToolCall(parameters, onToolCall),
                    "editor/control" => HandleControl(parameters),
                    "ping" => new JsonObject(),
                    _ => throw new JsonRpcException(-32601, $"Method not found: '{method}'.")
                };
                if (id is null)
                {
                    return null;
                }

                return BuildResultResponse(id, result);
            }
            catch (JsonRpcException exception)
            {
                return BuildErrorResponse(id, exception.Code, exception.Message, exception.Data);
            }
            catch (Exception exception) when (
                exception is ArgumentException or InvalidOperationException or FormatException or
                    KeyNotFoundException or IOException or JsonException or McpToolException)
            {
                return BuildErrorResponse(id, -32000, exception.Message);
            }
            catch (Exception exception)
            {
                return BuildErrorResponse(id, -32603, $"Internal error: {exception.Message}");
            }
        }
    }

    private JsonNode HandleToolCall(JsonElement parameters, Action<string, bool>? onToolCall)
    {
        if (!parameters.TryGetProperty("name", out var nameElement) ||
            nameElement.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(nameElement.GetString()))
        {
            throw new JsonRpcException(-32602, "Invalid params: 'name' is required.");
        }

        var name = nameElement.GetString()!;
        JsonElement? arguments = null;
        if (parameters.TryGetProperty("arguments", out var argumentsElement) &&
            argumentsElement.ValueKind != JsonValueKind.Null)
        {
            if (argumentsElement.ValueKind != JsonValueKind.Object)
            {
                throw new JsonRpcException(-32602, "Invalid params: 'arguments' must be an object.");
            }

            arguments = argumentsElement;
        }

        McpToolCallResult callResult;
        try
        {
            callResult = _registry!.CallTool(name, arguments);
        }
        catch (JsonRpcException)
        {
            throw;
        }
        catch (McpToolException exception)
        {
            callResult = new McpToolCallResult(true, JsonSerializer.Serialize(
                new Dictionary<string, object?> { ["ok"] = false, ["error"] = exception.Message },
                _jsonOptions));
        }
        catch (Exception exception) when (
            exception is ArgumentException or InvalidOperationException or FormatException or
                KeyNotFoundException or IOException or JsonException or NotImplementedException)
        {
            callResult = new McpToolCallResult(true, JsonSerializer.Serialize(
                new Dictionary<string, object?> { ["ok"] = false, ["error"] = exception.Message },
                _jsonOptions));
        }

        onToolCall?.Invoke(name, callResult.IsError);
        return new JsonObject
        {
            ["content"] = new JsonArray
            {
                new JsonObject
                {
                    ["type"] = "text",
                    ["text"] = callResult.Text
                }
            },
            ["isError"] = callResult.IsError
        };
    }

    private JsonNode HandleControl(JsonElement parameters)
    {
        if (!parameters.TryGetProperty("action", out var actionElement) ||
            actionElement.ValueKind != JsonValueKind.String)
        {
            throw new JsonRpcException(-32602, "Invalid params: 'action' is required.");
        }

        var action = actionElement.GetString()!.Trim().ToLowerInvariant();
        if (action is "focus_camera" or "start_playtest" or "stop_playtest" or
            "preview_camera_shot" or "preview_unit_pov" or "play_selected_sequence" or
            "scrub_sequence_tick" or "stop_preview" or "preview_atmosphere" or
            "capture_shot_preview")
        {
            if (ControlHandler is null)
            {
                return new JsonObject { ["ok"] = true, ["action"] = action, ["applied"] = false };
            }

            var handled = ControlHandler(action, parameters);
            if (handled is JsonObject obj && !obj.ContainsKey("action"))
            {
                obj["action"] = action;
            }

            return handled ?? new JsonObject { ["ok"] = true, ["action"] = action };
        }

        throw new JsonRpcException(-32602, $"Unknown editor/control action '{action}'.");
    }

    private bool TokenMatches(string? candidate)
    {
        if (candidate is null)
        {
            return false;
        }

        var expected = Encoding.UTF8.GetBytes(Token);
        var actual = Encoding.UTF8.GetBytes(candidate);
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private static string BuildResultResponse(JsonNode? id, JsonNode? result)
    {
        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id?.DeepClone(),
            ["result"] = result?.DeepClone() ?? new JsonObject()
        };
        return response.ToJsonString();
    }

    private static string BuildErrorResponse(JsonNode? id, int code, string message, object? data = null)
    {
        var error = new JsonObject
        {
            ["code"] = code,
            ["message"] = message
        };
        if (data is not null)
        {
            error["data"] = JsonSerializer.SerializeToNode(data);
        }

        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id?.DeepClone(),
            ["error"] = error
        };
        return response.ToJsonString();
    }

    private void WriteDiscoveryFiles()
    {
        RemoveDiscoveryFiles();
        var payload = JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["host"] = DefaultHost,
            ["port"] = Port,
            ["token"] = Token,
            ["pid"] = Environment.ProcessId
        }, _jsonOptions);
        var files = new[]
        {
            Path.Combine(_customMapsDir, "editor-bridge.json"),
            Path.Combine(Path.GetTempPath(), "vibecraft-editor-bridge.json")
        };
        foreach (var file in files)
        {
            try
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(file));
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                File.WriteAllText(file, payload);
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                _discoveryFiles.Add(Path.GetFullPath(file));
            }
            catch
            {
                // Discovery is best-effort; the temp file fallback may still succeed.
            }
        }
    }

    private void RemoveDiscoveryFiles()
    {
        foreach (var file in _discoveryFiles)
        {
            try
            {
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // Ignore cleanup races.
            }
        }

        foreach (var file in new[]
                 {
                     Path.Combine(_customMapsDir, "editor-bridge.json"),
                     Path.Combine(Path.GetTempPath(), "vibecraft-editor-bridge.json")
                 })
        {
            try
            {
                if (File.Exists(file))
                {
                    var text = File.ReadAllText(file);
                    if (text.Contains($"\"token\":\"{Token}\"", StringComparison.Ordinal) ||
                        text.Contains($"\"token\": \"{Token}\"", StringComparison.Ordinal))
                    {
                        File.Delete(file);
                    }
                }
            }
            catch
            {
                // Ignore cleanup races.
            }
        }

        _discoveryFiles.Clear();
    }

    private static string? ReadBoundedLine(StreamReader reader, int maxChars, out bool exceeded)
    {
        exceeded = false;
        var sb = new StringBuilder(256);
        var sawAny = false;
        while (true)
        {
            var next = reader.Read();
            if (next < 0)
            {
                return sawAny ? sb.ToString() : null;
            }

            sawAny = true;
            if (next == '\n')
            {
                if (sb.Length > 0 && sb[^1] == '\r')
                {
                    sb.Length--;
                }

                return sb.ToString();
            }

            if (sb.Length >= maxChars)
            {
                exceeded = true;
                return null;
            }

            sb.Append((char)next);
        }
    }
}
