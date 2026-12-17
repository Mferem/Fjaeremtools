using System.IO.Pipes;

namespace Fjaeremtools.Protocol;

/// <summary>
/// Pipe-lytteren som kjører i Revit. Hver tilkobling får sin egen oppgave, og hver linje inn er én
/// forespørsel. Handleren kalles på en bakgrunnstråd: den skal aldri røre Revit-API-et selv, men
/// sende jobben videre til Revit sin tråd.
/// </summary>
public sealed class PipeHost : IDisposable
{
    private readonly string _pipeName;
    private readonly Func<PipeRequest, CancellationToken, Task<PipeResponse>> _handler;
    private readonly Action<string> _log;
    private readonly int _maxInstances;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    public PipeHost(
        string pipeName,
        Func<PipeRequest, CancellationToken, Task<PipeResponse>> handler,
        Action<string>? log = null,
        int maxInstances = 4)
    {
        _pipeName = pipeName;
        _handler = handler;
        _log = log ?? (_ => { });
        _maxInstances = maxInstances;
    }

    public string PipeName => _pipeName;

    public void Start() => _loop ??= Task.Run(() => AcceptLoopAsync(_cts.Token));

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            NamedPipeServerStream server;
            try
            {
                // CurrentUserOnly: bare den innloggede brukeren kan koble til.
                server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.InOut,
                    _maxInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            }
            catch (IOException ex)
            {
                // Alle instanser er i bruk. Vent litt og prøv igjen.
                _log($"Pipe opptatt: {ex.Message}");
                if (!await DelayAsync(500, ct)) break;
                continue;
            }

            try
            {
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                server.Dispose();
                break;
            }
            catch (Exception ex)
            {
                _log($"Tilkobling feilet: {ex.Message}");
                server.Dispose();
                if (!await DelayAsync(200, ct)) break;
                continue;
            }

            _ = Task.Run(() => HandleConnectionAsync(server, ct), CancellationToken.None);
        }
    }

    private async Task HandleConnectionAsync(NamedPipeServerStream server, CancellationToken ct)
    {
        try
        {
            using (server)
            using (var reader = new StreamReader(server, PipeJson.Utf8, false, 8192, leaveOpen: true))
            using (var writer = new StreamWriter(server, PipeJson.Utf8, 8192, leaveOpen: true) { AutoFlush = true, NewLine = "\n" })
            {
                while (!ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                    if (line is null) break;
                    if (line.Length == 0) continue;

                    PipeResponse response;
                    PipeRequest? request = null;
                    try
                    {
                        request = PipeJson.Deserialize<PipeRequest>(line);
                        response = await _handler(request, ct).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        _log($"Feil i forespørsel {request?.Tool}: {ex}");
                        response = PipeResponse.Failure(request?.Id ?? "", $"{ex.GetType().Name}: {ex.Message}");
                    }

                    await writer.WriteLineAsync(PipeJson.Serialize(response).AsMemory(), ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (IOException)
        {
            // Broen koblet fra. Helt normalt.
        }
        catch (Exception ex)
        {
            _log($"Uventet feil på pipen: {ex}");
        }
    }

    private static async Task<bool> DelayAsync(int ms, CancellationToken ct)
    {
        try
        {
            await Task.Delay(ms, ct).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(2)); } catch { /* avslutter uansett */ }
        _cts.Dispose();
    }
}
