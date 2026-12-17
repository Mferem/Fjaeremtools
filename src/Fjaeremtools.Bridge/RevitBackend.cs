using System.Diagnostics;
using System.Reflection;
using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Bridge;

/// <summary>Resultatet av et verktøykall, før det pakkes inn i MCP-format.</summary>
internal sealed record ToolOutcome(JsonNode? Content, bool IsError)
{
    public static ToolOutcome Ok(JsonNode? content) => new(content, false);

    public static ToolOutcome Fail(string message) => new(new JsonObject { ["error"] = message }, true);
}

internal interface IToolBackend
{
    Task<ToolOutcome> CallAsync(ToolDefinition tool, JsonObject args, CancellationToken ct);
}

/// <summary>Utfører verktøyene: noen i broen, resten videresendt til Revit over pipen.</summary>
internal sealed class RevitBackend : IToolBackend
{
    private readonly RevitSessions _sessions;
    private readonly BridgeLog _log;

    public RevitBackend(RevitSessions sessions, BridgeLog log)
    {
        _sessions = sessions;
        _log = log;
    }

    public static string Version { get; } =
        typeof(RevitBackend).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? "0.0.0";

    /// <summary>
    /// Hvor lenge broen venter på Revit. Romslig med vilje: prøvekjøringer med kollisjonssjekk har
    /// tatt over 30 s, og et for kort tidsavbrudd fikk Claude til å kjøre samme jobb på nytt.
    /// </summary>
    public static TimeSpan ResponseTimeout { get; set; } = ReadTimeoutFromEnvironment();

    public static TimeSpan ConnectTimeout { get; set; } = TimeSpan.FromSeconds(5);

    public async Task<ToolOutcome> CallAsync(ToolDefinition tool, JsonObject args, CancellationToken ct)
    {
        return tool.Name switch
        {
            "get_revit_status" => await GetStatusAsync(ct).ConfigureAwait(false),
            "select_revit_session" => await SelectAsync(args, ct).ConfigureAwait(false),
            _ when tool.Host == ToolHost.Revit => await ForwardAsync(tool, args, ct).ConfigureAwait(false),
            _ => ToolOutcome.Fail($"Tool {tool.Name} is not implemented in the bridge."),
        };
    }

    private JsonObject BridgeInfo() => new()
    {
        ["version"] = Version,
        ["timeout_s"] = (int)ResponseTimeout.TotalSeconds,
    };

    private async Task<ToolOutcome> GetStatusAsync(CancellationToken ct)
    {
        var sessions = await _sessions.ListAsync(ct).ConfigureAwait(false);
        var (chosen, error) = _sessions.Choose(sessions);

        var result = new JsonObject
        {
            ["bridge"] = BridgeInfo(),
            ["sessions"] = new JsonArray(sessions.Select(s => (JsonNode)s.ToJson(s == chosen)).ToArray()),
        };

        if (chosen is null)
        {
            result["revit"] = null;
            result["message"] = error;
            return ToolOutcome.Ok(result);
        }

        try
        {
            var (revit, timings) = await CallRevitAsync(chosen, GetRevitStatusToolName, new JsonObject(), ct)
                .ConfigureAwait(false);
            result["revit"] = revit;
            result["timings"] = timings;
            return ToolOutcome.Ok(result);
        }
        catch (Exception ex) when (ex is RevitUnavailableException or RevitTimeoutException or RevitToolException)
        {
            result["revit"] = null;
            result["message"] = ex.Message;
            return new ToolOutcome(result, true);
        }
    }

    private const string GetRevitStatusToolName = "get_revit_status";

    private async Task<ToolOutcome> SelectAsync(JsonObject args, CancellationToken ct)
    {
        if (args["process_id"] is not JsonValue v || !v.TryGetValue<int>(out var pid))
        {
            return ToolOutcome.Fail("process_id must be an integer.");
        }

        var sessions = await _sessions.ListAsync(ct).ConfigureAwait(false);
        var match = sessions.FirstOrDefault(s => s.ProcessId == pid);
        if (match is null)
        {
            return ToolOutcome.Fail($"No Revit with process_id {pid}. Call get_revit_status to see the open windows.");
        }

        _sessions.Select(pid);
        return ToolOutcome.Ok(new JsonObject { ["selected"] = match.ToJson(true) });
    }

    private async Task<ToolOutcome> ForwardAsync(ToolDefinition tool, JsonObject args, CancellationToken ct)
    {
        var sessions = await _sessions.ListAsync(ct).ConfigureAwait(false);
        var (chosen, error) = _sessions.Choose(sessions);
        if (chosen is null) return ToolOutcome.Fail(error!);

        try
        {
            var (result, timings) = await CallRevitAsync(chosen, tool.Name, args, ct).ConfigureAwait(false);
            if (result is JsonObject obj)
            {
                obj["timings"] = timings;
                return ToolOutcome.Ok(obj);
            }
            return ToolOutcome.Ok(new JsonObject { ["result"] = result, ["timings"] = timings });
        }
        catch (RevitTimeoutException ex)
        {
            return ToolOutcome.Fail(
                $"{ex.Message} The call may still be running in Revit. " +
                "Do not repeat it; check with get_revit_status first.");
        }
        catch (Exception ex) when (ex is RevitUnavailableException or RevitToolException)
        {
            return ToolOutcome.Fail(ex.Message);
        }
    }

    private async Task<(JsonNode? Result, JsonObject Timings)> CallRevitAsync(
        RevitSession session, string toolName, JsonObject args, CancellationToken ct)
    {
        var sw = Stopwatch.StartNew();
        var request = new PipeRequest { Tool = toolName, Args = (JsonObject)args.DeepClone() };
        _log.Write($"-> Revit {session.ProcessId}: {toolName}");
        var response = await PipeClient.CallAsync(session.Id.PipeName, request, ConnectTimeout, ResponseTimeout, ct)
            .ConfigureAwait(false);
        sw.Stop();
        _log.Write($"<- Revit {session.ProcessId}: {toolName} ok={response.Ok} {sw.ElapsedMilliseconds} ms");

        var timings = new JsonObject
        {
            ["total_ms"] = sw.ElapsedMilliseconds,
            ["queue_ms"] = response.Timings?.QueueMs,
            ["revit_ms"] = response.Timings?.ExecuteMs,
        };

        if (!response.Ok) throw new RevitToolException(response.Error ?? "Unknown error in Revit.");
        return (response.Result, timings);
    }

    private static TimeSpan ReadTimeoutFromEnvironment()
    {
        var raw = Environment.GetEnvironmentVariable("FJAEREMTOOLS_TIMEOUT_S");
        return int.TryParse(raw, out var s) && s > 0 ? TimeSpan.FromSeconds(s) : TimeSpan.FromMinutes(10);
    }
}

internal sealed class RevitToolException(string message) : Exception(message);
