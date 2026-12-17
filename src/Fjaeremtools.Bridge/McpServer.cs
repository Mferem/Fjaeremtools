using System.Text.Json;
using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Bridge;

/// <summary>
/// Den lille delen av MCP vi trenger: initialize, ping, tools/list og tools/call (JSON-RPC 2.0).
/// Skrevet for hånd for å slippe en ekstra avhengighet. Ren logikk uten I/O, så den kan testes.
/// </summary>
internal sealed class McpServer
{
    /// <summary>Protokollversjoner vi støtter, nyeste først.</summary>
    public static readonly string[] SupportedProtocolVersions =
        ["2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05"];

    private readonly IToolBackend _backend;
    private readonly BridgeLog _log;

    public McpServer(IToolBackend backend, BridgeLog log)
    {
        _backend = backend;
        _log = log;
    }

    /// <summary>Behandler én JSON-RPC-melding. Gir null når det ikke skal svares (varsler).</summary>
    public async Task<JsonObject?> HandleAsync(JsonObject message, CancellationToken ct)
    {
        var method = message["method"]?.GetValue<string>();
        var hasId = message.TryGetPropertyValue("id", out var idNode);
        if (method is null)
        {
            return hasId ? Error(idNode, -32600, "Invalid request.") : null;
        }

        try
        {
            JsonNode? result = method switch
            {
                "initialize" => Initialize(message["params"] as JsonObject),
                "ping" => new JsonObject(),
                "tools/list" => ToolsList(),
                "tools/call" => await ToolsCallAsync(message["params"] as JsonObject, ct).ConfigureAwait(false),
                _ when !hasId => null, // notifications/initialized, notifications/cancelled osv.
                _ => throw new McpException(-32601, $"Method not found: {method}"),
            };

            if (!hasId) return null;
            return new JsonObject { ["jsonrpc"] = "2.0", ["id"] = idNode?.DeepClone(), ["result"] = result };
        }
        catch (McpException ex)
        {
            return hasId ? Error(idNode, ex.Code, ex.Message) : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Write($"Feil i {method}: {ex}");
            return hasId ? Error(idNode, -32603, ex.Message) : null;
        }
    }

    private static JsonObject Initialize(JsonObject? p)
    {
        var requested = p?["protocolVersion"]?.GetValue<string>();
        var version = requested is not null && SupportedProtocolVersions.Contains(requested)
            ? requested
            : SupportedProtocolVersions[0];

        return new JsonObject
        {
            ["protocolVersion"] = version,
            ["capabilities"] = new JsonObject { ["tools"] = new JsonObject { ["listChanged"] = false } },
            ["serverInfo"] = new JsonObject
            {
                ["name"] = ToolCatalog.ServerName,
                ["title"] = "Fjæremtools for Revit",
                ["version"] = RevitBackend.Version,
            },
            ["instructions"] = ToolCatalog.Instructions,
        };
    }

    private static JsonObject ToolsList() => new()
    {
        ["tools"] = new JsonArray(ToolCatalog.All.Select(t => (JsonNode)t.ToMcp()).ToArray()),
    };

    private async Task<JsonObject> ToolsCallAsync(JsonObject? p, CancellationToken ct)
    {
        var name = p?["name"]?.GetValue<string>() ?? throw new McpException(-32602, "Missing tool name.");
        var tool = ToolCatalog.Find(name) ?? throw new McpException(-32602, $"Unknown tool: {name}");
        var args = p?["arguments"] as JsonObject ?? new JsonObject();

        var outcome = await _backend.CallAsync(tool, args, ct).ConfigureAwait(false);
        var text = outcome.Content?.ToJsonString(PipeJson.Options) ?? "null";

        return new JsonObject
        {
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
            ["isError"] = outcome.IsError,
        };
    }

    private static JsonObject Error(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };

    /// <summary>Leser én linje fra stdio. Ugyldig JSON gir et parse-feil-svar.</summary>
    public static JsonObject? ParseLine(string line, out JsonObject? parseError)
    {
        parseError = null;
        try
        {
            if (JsonNode.Parse(line) is JsonObject obj) return obj;
            parseError = Error(null, -32600, "Expected a JSON object.");
        }
        catch (JsonException ex)
        {
            parseError = Error(null, -32700, "Parse error: " + ex.Message);
        }
        return null;
    }
}

internal sealed class McpException(int code, string message) : Exception(message)
{
    public int Code { get; } = code;
}
