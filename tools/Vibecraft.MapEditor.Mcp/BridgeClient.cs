using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Vibecraft.MapEditor.Mcp;

/// <summary>Contents of an editor-bridge.json discovery file.</summary>
public sealed record BridgeDiscovery(string Host, int Port, string? Token, int? Pid = null);

/// <summary>
/// Loopback TCP client for the optional live in-game Godot editor bridge.
/// Every connection is authenticated with the per-session random token from
/// the discovery file and exchanges newline-delimited JSON-RPC 2.0 messages.
/// When not connected, the MCP server edits its in-memory MapEditorSession.
/// </summary>
public sealed class BridgeClient : IDisposable
{
    private readonly object _sync = new();
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;
    private int _nextId;

    public BridgeClient()
    {
    }

    public BridgeClient(string host, int port, string? token = null)
    {
        Host = host;
        Port = port;
        Token = token;
    }

    public string Host { get; private set; } = string.Empty;

    public int Port { get; private set; }

    public string? Token { get; private set; }

    public bool IsConnected => _client?.Connected == true && _writer is not null && _reader is not null;

    public void Configure(string host, int port, string? token = null)
    {
        if (string.IsNullOrWhiteSpace(host))
        {
            throw new McpToolException("Bridge host must not be empty.");
        }

        if (port <= 0 || port > 65535)
        {
            throw new McpToolException("Bridge port must be between 1 and 65535.");
        }

        Disconnect();
        Host = host.Trim();
        Port = port;
        Token = string.IsNullOrWhiteSpace(token) ? null : token.Trim();
    }

    public void Connect()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            throw new McpToolException("Bridge host is not configured.");
        }

        if (Port <= 0 || Port > 65535)
        {
            throw new McpToolException("Bridge port is not configured.");
        }

        Disconnect();
        var client = new TcpClient();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            client.ConnectAsync(Host, Port, timeout.Token).AsTask().GetAwaiter().GetResult();
        }
        catch (Exception exception)
        {
            client.Dispose();
            throw new McpToolException(
                $"Could not connect to editor bridge at {Host}:{Port}: {exception.Message}");
        }

        var stream = client.GetStream
        ();
        stream.ReadTimeout = 15000;
        stream.WriteTimeout = 15000;
        _client = client;
        _reader = new StreamReader(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            detectEncodingFromByteOrderMarks: false,
            bufferSize: 1024,
            leaveOpen: true);
        _writer = new StreamWriter(
            stream,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            bufferSize: 1024,
            leaveOpen: true)
        {
            AutoFlush = true,
            NewLine = "\n"
        };
    }

    public void Disconnect()
    {
        lock (_sync)
        {
            DisconnectCore();
        }
    }

    /// <summary>Forwards a tools/call to the live editor. Returns null when disconnected.</summary>
    public McpToolCallResult? ForwardToolCall(string name, JsonElement? arguments)
    {
        if (!IsConnected)
        {
            return null;
        }

        var parameters = new Dictionary<string, object?>
        {
            ["name"] = name,
            ["arguments"] = arguments.HasValue
                ? JsonSerializer.SerializeToNode(arguments.Value, McpJson.Options)
                : new JsonObject()
        };
        if (!string.IsNullOrEmpty(Token))
        {
            parameters["token"] = Token;
        }

        var result = SendRequest("tools/call", parameters);
        var isError = false;
        var text = string.Empty;
        if (result is JsonObject resultObject)
        {
            if (resultObject["isError"] is JsonValue errorValue && errorValue.TryGetValue<bool>(out var parsedError))
            {
                isError = parsedError;
            }

            if (resultObject["content"] is JsonArray content && content.Count > 0)
            {
                text = content[0]?["text"]?.GetValue<string>() ?? string.Empty;
            }
        }

        return new McpToolCallResult(isError, text);
    }

    /// <summary>Sends an editor/control request such as focus_camera or start_playtest.</summary>
    public JsonNode? SendControl(string action, IReadOnlyDictionary<string, object?>? extras = null)
    {
        if (!IsConnected)
        {
            throw new McpToolException("No live editor bridge is connected.");
        }

        var parameters = new Dictionary<string, object?> { ["action"] = action };
        if (!string.IsNullOrEmpty(Token))
        {
            parameters["token"] = Token;
        }

        if (extras is not null)
        {
            foreach (var (key, value) in extras)
            {
                parameters[key] = value;
            }
        }

        return SendRequest("editor/control", parameters);
    }

    public Dictionary<string, object?> Describe() => new()
    {
        ["configured"] = !string.IsNullOrWhiteSpace(Host),
        ["connected"] = IsConnected,
        ["host"] = string.IsNullOrWhiteSpace(Host) ? null : Host,
        ["port"] = Port > 0 ? Port : null,
        ["tokenConfigured"] = !string.IsNullOrEmpty(Token)
    };

    public static BridgeDiscovery? TryReadDiscovery(params string?[] directories)
    {
        var candidates = new List<string>();
        var explicitFile = Environment.GetEnvironmentVariable("VIBECRAFT_EDITOR_BRIDGE_FILE");
        if (!string.IsNullOrWhiteSpace(explicitFile))
        {
            candidates.Add(explicitFile!);
        }

        foreach (var directory in directories)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            var fullPath = Path.GetFullPath(directory);
            if (Directory.Exists(fullPath))
            {
                candidates.Add(Path.Combine(fullPath, "editor-bridge.json"));
            }
            else if (File.Exists(fullPath))
            {
                candidates.Add(fullPath);
            }
        }

        candidates.Add(Path.Combine(Path.GetTempPath(), "editor-bridge.json"));
        candidates.Add(Path.Combine(Path.GetTempPath(), "vibecraft-editor-bridge.json"));

        foreach (var file in candidates)
        {
            if (!File.Exists(file))
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(File.ReadAllText(file));
                var root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                var host = root.TryGetProperty("host", out var hostElement) &&
                           hostElement.ValueKind == JsonValueKind.String
                    ? hostElement.GetString() ?? "127.0.0.1"
                    : "127.0.0.1";
                if (!root.TryGetProperty("port", out var portElement) ||
                    !portElement.TryGetInt32(out var port) || port <= 0)
                {
                    continue;
                }

                var token = root.TryGetProperty("token", out var tokenElement) &&
                            tokenElement.ValueKind == JsonValueKind.String
                    ? tokenElement.GetString()
                    : null;
                int? pid = root.TryGetProperty("pid", out var pidElement) &&
                           pidElement.TryGetInt32(out var parsedPid)
                    ? parsedPid
                    : null;
                return new BridgeDiscovery(host, port, token, pid);
            }
            catch
            {
                // Ignore malformed or stale discovery files and keep searching.
            }
        }

        return null;
    }

    public void Dispose()
    {
        Disconnect();
    }

    private JsonNode? SendRequest(string method, Dictionary<string, object?> parameters)
    {
        lock (_sync)
        {
            if (_writer is null || _reader is null)
            {
                throw new McpToolException("No live editor bridge is connected.");
            }

            var id = ++_nextId;
            var message = new JsonObject
            {
                ["jsonrpc"] = "2.0",
                ["id"] = id,
                ["method"] = method,
                ["params"] = JsonSerializer.SerializeToNode(parameters, McpJson.Options)
            };

            try
            {
                _writer.WriteLine(message.ToJsonString(McpJson.Options));
            }
            catch (Exception exception)
            {
                DisconnectCore();
                throw new McpToolException($"Lost connection to editor bridge: {exception.Message}");
            }

            try
            {
                while (true)
                {
                    var line = _reader.ReadLine();
                    if (line is null)
                    {
                        DisconnectCore();
                        throw new McpToolException("Editor bridge closed the connection.");
                    }

                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    JsonObject? response;
                    try
                    {
                        response = JsonNode.Parse(line) as JsonObject;
                    }
                    catch (JsonException)
                    {
                        continue;
                    }

                    if (response is null || response["id"] is null)
                    {
                        continue;
                    }

                    int? responseId = null;
                    if (response["id"] is JsonValue idValue && idValue.TryGetValue<int>(out var parsedId))
                    {
                        responseId = parsedId;
                    }

                    if (responseId != id)
                    {
                        continue;
                    }

                    if (response["error"] is JsonObject error)
                    {
                        var errorMessage = error["message"]?.GetValue<string>() ?? "Editor bridge returned an error.";
                        throw new McpToolException(errorMessage);
                    }

                    return response["result"]?.DeepClone();
                }
            }
            catch (McpToolException)
            {
                throw;
            }
            catch (Exception exception)
            {
                DisconnectCore();
                throw new McpToolException($"Editor bridge response failed: {exception.Message}");
            }
        }
    }

    private void DisconnectCore()
    {
        try
        {
            _writer?.Dispose();
        }
        catch
        {
            // Ignore shutdown errors on a dead socket.
        }

        try
        {
            _reader?.Dispose();
        }
        catch
        {
            // Ignore shutdown errors on a dead socket.
        }

        try
        {
            _client?.Dispose();
        }
        catch
        {
            // Ignore shutdown errors on a dead socket.
        }

        _writer = null;
        _reader = null;
        _client = null;
    }
}
