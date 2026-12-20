using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Vibecraft.MapEditor.Mcp;

/// <summary>Shared serializer configuration for MCP payloads and bridge traffic.</summary>
internal static class McpJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };
}

/// <summary>JSON-RPC protocol-level error.</summary>
public sealed class JsonRpcException : Exception
{
    public JsonRpcException(int code, string message, object? data = null)
        : base(message)
    {
        Code = code;
        Data = data;
    }

    public int Code { get; }

    public new object? Data { get; }
}

/// <summary>Tool-level authoring/argument error reported in a tools/call result with isError=true.</summary>
public sealed class McpToolException : Exception
{
    public McpToolException(string message)
        : base(message)
    {
    }
}

/// <summary>Result of an MCP tools/call invocation.</summary>
public sealed record McpToolCallResult(bool IsError, string Text);

/// <summary>
/// Stdio newline-delimited JSON-RPC 2.0 MCP transport loop. All diagnostics go
/// to the provided log callback (Console.Error in Program.cs); standard output
/// is reserved exclusively for protocol messages.
/// </summary>
public sealed class McpProtocol
{
    public const string ServerName = "vibecraft-map-editor";
    public const string ServerVersion = "1.0.0";
    public const string DefaultProtocolVersion = "2024-11-05";

    private readonly McpToolRegistry _registry;
    private readonly TextReader _input;
    private readonly TextWriter _output;
    private readonly Action<string>? _log;

    public McpProtocol(McpToolRegistry registry, TextReader input, TextWriter output, Action<string>? log = null)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _input = input ?? throw new ArgumentNullException(nameof(input));
        _output = output ?? throw new ArgumentNullException(nameof(output));
        _log = log;
    }

    public int Run()
    {
        string? line;
        while ((line = _input.ReadLine()) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            HandleLine(line);
        }

        return 0;
    }

    /// <summary>Processes a single decoded JSON-RPC message line (exposed for tests).</summary>
    public void HandleLine(string line)
    {
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(line);
        }
        catch (JsonException exception)
        {
            WriteError(null, -32700, $"Parse error: {exception.Message}");
            return;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                WriteError(null, -32600, "Invalid Request: root must be a JSON object.");
                return;
            }

            var hasId = root.TryGetProperty("id", out var idElement);
            JsonNode? id = hasId ? ParseId(idElement) : null;

            if (!root.TryGetProperty("method", out var methodElement) ||
                methodElement.ValueKind != JsonValueKind.String)
            {
                WriteError(id, -32600, "Invalid Request: missing 'method'.");
                return;
            }

            var method = methodElement.GetString() ?? string.Empty;
            JsonElement? parameters = root.TryGetProperty("params", out var paramsElement)
                ? paramsElement
                : null;

            try
            {
                var result = HandleMethod(method, parameters);
                if (hasId)
                {
                    WriteResult(id, result);
                }
            }
            catch (JsonRpcException exception)
            {
                if (hasId)
                {
                    WriteError(id, exception.Code, exception.Message, exception.Data);
                }
                else
                {
                    _log?.Invoke($"notification '{method}' failed: {exception.Message}");
                }
            }
            catch (Exception exception)
            {
                if (hasId)
                {
                    WriteError(id, -32603, $"Internal error: {exception.Message}");
                }
                else
                {
                    _log?.Invoke($"notification '{method}' failed: {exception}");
                }
            }
        }
    }

    private object? HandleMethod(string method, JsonElement? parameters)
    {
        switch (method)
        {
            case "initialize":
            {
                var requestedVersion = TryGetString(parameters, "protocolVersion");
                return new Dictionary<string, object?>
                {
                    ["protocolVersion"] = string.IsNullOrWhiteSpace(requestedVersion)
                        ? DefaultProtocolVersion
                        : requestedVersion,
                    ["capabilities"] = new Dictionary<string, object?>
                    {
                        ["tools"] = new Dictionary<string, object?> { ["listChanged"] = false },
                        ["resources"] = new Dictionary<string, object?>
                        {
                            ["subscribe"] = false,
                            ["listChanged"] = false
                        },
                        ["prompts"] = new Dictionary<string, object?> { ["listChanged"] = false }
                    },
                    ["serverInfo"] = new Dictionary<string, object?>
                    {
                        ["name"] = ServerName,
                        ["version"] = ServerVersion
                    },
                    ["instructions"] =
                        "Vibecraft headless map editor. Author v2 maps, areas, triggers and " +
                        "pre-placed entities, validate them, simulate deterministic playtests, " +
                        "and optionally drive a live in-game Godot editor through bridge_control."
                };
            }
            case "notifications/initialized":
            case "notifications/cancelled":
            case "notifications/roots/list_changed":
                return null;
            case "ping":
                return new Dictionary<string, object?>();
            case "logging/setLevel":
                return new Dictionary<string, object?>();
            case "roots/list":
                return new Dictionary<string, object?> { ["roots"] = Array.Empty<object>() };
            case "tools/list":
                return new Dictionary<string, object?> { ["tools"] = _registry.ToolDefinitions };
            case "tools/call":
            {
                var name = TryGetString(parameters, "name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new JsonRpcException(-32602, "Invalid params: 'name' is required.");
                }

                JsonElement? arguments = null;
                if (parameters.HasValue &&
                    parameters.Value.ValueKind == JsonValueKind.Object &&
                    parameters.Value.TryGetProperty("arguments", out var argumentsElement) &&
                    argumentsElement.ValueKind != JsonValueKind.Null)
                {
                    if (argumentsElement.ValueKind != JsonValueKind.Object)
                    {
                        throw new JsonRpcException(-32602, "Invalid params: 'arguments' must be an object.");
                    }

                    arguments = argumentsElement;
                }

                var result = _registry.CallTool(name!, arguments);
                return new Dictionary<string, object?>
                {
                    ["content"] = new[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["type"] = "text",
                            ["text"] = result.Text
                        }
                    },
                    ["isError"] = result.IsError
                };
            }
            case "resources/list":
                return new Dictionary<string, object?> { ["resources"] = _registry.ResourceDefinitions };
            case "resources/read":
            {
                var uri = TryGetString(parameters, "uri");
                if (string.IsNullOrWhiteSpace(uri))
                {
                    throw new JsonRpcException(-32602, "Invalid params: 'uri' is required.");
                }

                string text;
                string mimeType;
                try
                {
                    (mimeType, text) = _registry.ReadResource(uri!);
                }
                catch (McpToolException exception)
                {
                    throw new JsonRpcException(-32002, exception.Message);
                }

                return new Dictionary<string, object?>
                {
                    ["contents"] = new[]
                    {
                        new Dictionary<string, object?>
                        {
                            ["uri"] = uri,
                            ["mimeType"] = mimeType,
                            ["text"] = text
                        }
                    }
                };
            }
            case "prompts/list":
                return new Dictionary<string, object?> { ["prompts"] = _registry.PromptDefinitions };
            case "prompts/get":
            {
                var name = TryGetString(parameters, "name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    throw new JsonRpcException(-32602, "Invalid params: 'name' is required.");
                }

                JsonElement? arguments = null;
                if (parameters.HasValue &&
                    parameters.Value.ValueKind == JsonValueKind.Object &&
                    parameters.Value.TryGetProperty("arguments", out var argumentsElement) &&
                    argumentsElement.ValueKind != JsonValueKind.Null)
                {
                    if (argumentsElement.ValueKind != JsonValueKind.Object)
                    {
                        throw new JsonRpcException(-32602, "Invalid params: 'arguments' must be an object.");
                    }

                    arguments = argumentsElement;
                }

                return _registry.GetPrompt(name!, arguments);
            }
            default:
                throw new JsonRpcException(-32601, $"Method not found: '{method}'.");
        }
    }

    private static string? TryGetString(JsonElement? element, string property)
    {
        if (!element.HasValue || element.Value.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return element.Value.TryGetProperty(property, out var value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static JsonNode? ParseId(JsonElement idElement) => idElement.ValueKind switch
    {
        JsonValueKind.Null => null,
        JsonValueKind.String => JsonValue.Create(idElement.GetString()),
        JsonValueKind.Number when idElement.TryGetInt64(out var integer) => JsonValue.Create(integer),
        JsonValueKind.Number => JsonValue.Create(idElement.GetDouble()),
        _ => null
    };

    private void WriteResult(JsonNode? id, object? result)
    {
        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id is null ? null : JsonNode.Parse(id.ToJsonString(McpJson.Options)),
            ["result"] = ToNode(result)
        };
        WriteMessage(response);
    }

    private void WriteError(JsonNode? id, int code, string message, object? data = null)
    {
        var error = new JsonObject
        {
            ["code"] = code,
            ["message"] = message
        };
        if (data is not null)
        {
            error["data"] = ToNode(data);
        }

        var response = new JsonObject
        {
            ["jsonrpc"] = "2.0",
            ["id"] = id is null ? null : JsonNode.Parse(id.ToJsonString(McpJson.Options)),
            ["error"] = error
        };
        WriteMessage(response);
    }

    private static JsonNode? ToNode(object? value) => value switch
    {
        null => null,
        JsonNode node => node.DeepClone(),
        _ => JsonSerializer.SerializeToNode(value, McpJson.Options)
    };

    private void WriteMessage(JsonNode message)
    {
        _output.WriteLine(message.ToJsonString(McpJson.Options));
        _output.Flush();
    }
}
