namespace Fjaeremtools.Bridge;

/// <summary>
/// Logger til stderr (Claude Desktop lagrer det i sin egen MCP-logg) og til fil.
/// stdout er reservert for MCP-protokollen og skal aldri brukes til noe annet.
/// </summary>
internal sealed class BridgeLog
{
    private readonly object _lock = new();
    private readonly string? _file;

    public BridgeLog(bool toFile = true)
    {
        if (!toFile) return;
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fjaeremtools", "logs");
            Directory.CreateDirectory(dir);
            _file = Path.Combine(dir, $"bridge-{DateTime.Now:yyyyMMdd}.log");
        }
        catch
        {
            _file = null;
        }
    }

    public void Write(string message)
    {
        var line = $"{DateTime.Now:HH:mm:ss.fff} [{Environment.ProcessId}] {message}";
        lock (_lock)
        {
            Console.Error.WriteLine(line);
            if (_file is null) return;
            try { File.AppendAllText(_file, line + Environment.NewLine); } catch { /* logging skal aldri stoppe broen */ }
        }
    }
}
