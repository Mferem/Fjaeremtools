using System.IO.Pipes;

namespace Fjaeremtools.Protocol;

/// <summary>Brukes av broen: én tilkobling per kall, så en omstart av Revit aldri etterlater en død forbindelse.</summary>
public static class PipeClient
{
    public static async Task<PipeResponse> CallAsync(
        string pipeName,
        PipeRequest request,
        TimeSpan connectTimeout,
        TimeSpan responseTimeout,
        CancellationToken ct = default)
    {
        using var client = new NamedPipeClientStream(
            ".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

        try
        {
            await client.ConnectAsync((int)connectTimeout.TotalMilliseconds, ct).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new RevitUnavailableException($"Fikk ikke kontakt med Revit på pipen {pipeName}.");
        }

        using var reader = new StreamReader(client, PipeJson.Utf8, false, 8192, leaveOpen: true);
        using var writer = new StreamWriter(client, PipeJson.Utf8, 8192, leaveOpen: true) { AutoFlush = true, NewLine = "\n" };

        await writer.WriteLineAsync(PipeJson.Serialize(request).AsMemory(), ct).ConfigureAwait(false);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(responseTimeout);
        string? line;
        try
        {
            line = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new RevitTimeoutException(responseTimeout);
        }

        if (line is null) throw new RevitUnavailableException("Revit lukket forbindelsen uten å svare.");
        return PipeJson.Deserialize<PipeResponse>(line);
    }
}

public sealed class RevitUnavailableException(string message) : Exception(message);

public sealed class RevitTimeoutException(TimeSpan timeout)
    : Exception($"Revit svarte ikke innen {timeout.TotalSeconds:0} s.")
{
    public TimeSpan Timeout { get; } = timeout;
}
