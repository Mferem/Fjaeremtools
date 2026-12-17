using System.Text;
using System.Text.Json.Nodes;
using Fjaeremtools.Bridge;
using Fjaeremtools.Protocol;

// Fjaeremtools.Bridge.exe            -> MCP-server over stdio (startes av Claude)
// Fjaeremtools.Bridge.exe --status   -> skriver status for Revit-øktene, for testing uten Claude
// Fjaeremtools.Bridge.exe --version

var log = new BridgeLog();
var sessions = new RevitSessions();
var backend = new RevitBackend(sessions, log);

if (args.Contains("--version"))
{
    Console.WriteLine(RevitBackend.Version);
    return 0;
}

if (args.Contains("--status"))
{
    var outcome = await backend.CallAsync(ToolCatalog.GetRevitStatus, new JsonObject(), CancellationToken.None);
    Console.WriteLine(outcome.Content?.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
    return outcome.IsError ? 1 : 0;
}

// Ta vare på ekte stdout til protokollen, og send alt annet som skrives med Console til stderr.
var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = false, NewLine = "\n" };
var stdin = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
Console.SetOut(Console.Error);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

log.Write($"Fjaeremtools.Bridge {RevitBackend.Version} startet.");
try
{
    await StdioHost.RunAsync(new McpServer(backend, log), stdin, stdout, log, cts.Token);
}
catch (OperationCanceledException)
{
}
log.Write("Avsluttet.");
return 0;
