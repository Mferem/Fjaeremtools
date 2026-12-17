using System.Text.Json.Nodes;
using Fjaeremtools.Bridge;
using Fjaeremtools.Protocol;
using Xunit;

namespace Fjaeremtools.Tests;

public class BridgeTests
{
    private static readonly BridgeLog Log = new(toFile: false);

    private static McpServer Server(IToolBackend? backend = null) =>
        new(backend ?? new RevitBackend(new RevitSessions(() => [], _ => null), Log), Log);

    private static JsonObject Rpc(object id, string method, JsonObject? p = null) => new()
    {
        ["jsonrpc"] = "2.0", ["id"] = JsonValue.Create(id), ["method"] = method, ["params"] = p,
    };

    [Fact]
    public async Task Initialize_EchoesSupportedVersion_AndSendsInstructions()
    {
        var r = await Server().HandleAsync(Rpc(1, "initialize", new JsonObject { ["protocolVersion"] = "2025-06-18" }), default);
        Assert.Equal("2025-06-18", r!["result"]!["protocolVersion"]!.GetValue<string>());
        Assert.Contains("millimetres", r["result"]!["instructions"]!.GetValue<string>());
    }

    [Fact]
    public async Task Initialize_UnknownVersion_FallsBackToNewest()
    {
        var r = await Server().HandleAsync(Rpc(1, "initialize", new JsonObject { ["protocolVersion"] = "1999-01-01" }), default);
        Assert.Equal(McpServer.SupportedProtocolVersions[0], r!["result"]!["protocolVersion"]!.GetValue<string>());
    }

    [Fact]
    public async Task Notification_GetsNoResponse()
    {
        var msg = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = "notifications/initialized" };
        Assert.Null(await Server().HandleAsync(msg, default));
    }

    [Fact]
    public async Task ToolsList_HasReadOnlyHint()
    {
        var r = await Server().HandleAsync(Rpc("a", "tools/list"), default);
        var tools = r!["result"]!["tools"]!.AsArray();
        var status = tools.Single(t => t!["name"]!.GetValue<string>() == "get_revit_status")!;
        Assert.True(status["annotations"]!["readOnlyHint"]!.GetValue<bool>());
        Assert.Equal("a", r["id"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnknownMethod_IsError()
    {
        var r = await Server().HandleAsync(Rpc(2, "nope"), default);
        Assert.Equal(-32601, r!["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task UnknownTool_IsProtocolError()
    {
        var r = await Server().HandleAsync(Rpc(3, "tools/call", new JsonObject { ["name"] = "nope" }), default);
        Assert.Equal(-32602, r!["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task Status_WithoutRevit_SaysSo()
    {
        var r = await Server().HandleAsync(Rpc(4, "tools/call", new JsonObject { ["name"] = "get_revit_status" }), default);
        var result = r!["result"]!;
        Assert.False(result["isError"]!.GetValue<bool>());
        var text = result["content"]![0]!["text"]!.GetValue<string>();
        Assert.Contains("No Revit", text);
    }

    [Fact]
    public void ParseLine_BadJson_GivesParseError()
    {
        Assert.Null(McpServer.ParseLine("{oops", out var err));
        Assert.Equal(-32700, err!["error"]!["code"]!.GetValue<int>());
    }

    [Fact]
    public async Task Status_ThroughRealPipe_ToFakeRevit()
    {
        var name = PipeNames.For(2025, Random.Shared.Next(100_000, 999_999));
        PipeNames.TryParse(name, out var id);
        using var host = new PipeHost(name, (req, _) => Task.FromResult(req.Tool == PipeJson.HelloTool
            ? PipeResponse.Success(req.Id, new JsonObject { ["activeDocument"] = "Testmodell" })
            : PipeResponse.Success(req.Id, new JsonObject { ["revit_version"] = "2025" }, new Timings { ExecuteMs = 3 })));
        host.Start();
        await Task.Delay(200);

        var backend = new RevitBackend(new RevitSessions(() => [id], _ => null), Log);
        var outcome = await backend.CallAsync(ToolCatalog.GetRevitStatus, new JsonObject(), default);

        Assert.False(outcome.IsError);
        Assert.Equal("2025", outcome.Content!["revit"]!["revit_version"]!.GetValue<string>());
        Assert.Equal("Testmodell", outcome.Content["sessions"]![0]!["active_document"]!.GetValue<string>());
        Assert.Equal(3, outcome.Content["timings"]!["revit_ms"]!.GetValue<long>());
    }

    [Fact]
    public void Choose_SeveralWindows_UsesTopmost_ThenSelection()
    {
        var a = new RevitSession(new PipeSessionId(2025, 10, "a"), null);
        var b = new RevitSession(new PipeSessionId(2026, 20, "b"), null);

        var none = new RevitSessions(() => [], _ => null);
        Assert.NotNull(none.Choose([a, b]).Error);

        var top = new RevitSessions(() => [], _ => 20);
        Assert.Same(b, top.Choose([a, b]).Session);

        top.Select(10);
        Assert.Same(a, top.Choose([a, b]).Session);

        // Valgt vindu lukket: faller tilbake til øverste.
        Assert.Same(b, top.Choose([b]).Session);
    }
}
