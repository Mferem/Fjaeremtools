using System.Text.Json.Nodes;
using Fjaeremtools.Protocol;

namespace Fjaeremtools.Bridge;

/// <summary>
/// Leser JSON-RPC-meldinger linje for linje fra Claude (stdin) og skriver svar til stdout.
/// Hvert kall behandles for seg, så et langt Revit-kall ikke blokkerer ping eller tools/list.
/// </summary>
internal static class StdioHost
{
    public static async Task RunAsync(McpServer server, TextReader input, TextWriter output, BridgeLog log, CancellationToken ct)
    {
        var writeLock = new SemaphoreSlim(1, 1);
        var running = new List<Task>();

        async Task WriteAsync(JsonObject message)
        {
            var json = message.ToJsonString(PipeJson.Options);
            await writeLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                await output.WriteAsync(json + "\n").ConfigureAwait(false);
                await output.FlushAsync(ct).ConfigureAwait(false);
            }
            finally
            {
                writeLock.Release();
            }
        }

        while (!ct.IsCancellationRequested)
        {
            var line = await input.ReadLineAsync(ct).ConfigureAwait(false);
            if (line is null) break; // Claude lukket stdin: avslutt.
            if (string.IsNullOrWhiteSpace(line)) continue;

            var message = McpServer.ParseLine(line, out var parseError);
            if (message is null)
            {
                await WriteAsync(parseError!).ConfigureAwait(false);
                continue;
            }

            running.RemoveAll(t => t.IsCompleted);
            running.Add(Task.Run(async () =>
            {
                try
                {
                    var response = await server.HandleAsync(message, ct).ConfigureAwait(false);
                    if (response is not null) await WriteAsync(response).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    log.Write($"Uventet feil: {ex}");
                }
            }, CancellationToken.None));
        }

        await Task.WhenAll(running).ConfigureAwait(false);
    }
}
