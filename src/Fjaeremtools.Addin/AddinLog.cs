namespace Fjaeremtools.Revit;

/// <summary>Enkel fillogg i %LOCALAPPDATA%\Fjaeremtools\logs.</summary>
internal static class AddinLog
{
    private static readonly object Lock = new();
    private static string? _file;

    public static void Init(string revitVersion)
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fjaeremtools", "logs");
            Directory.CreateDirectory(dir);
            _file = Path.Combine(dir, $"addin-{revitVersion}-{DateTime.Now:yyyyMMdd}.log");
        }
        catch
        {
            _file = null;
        }
    }

    public static void Write(string message)
    {
        if (_file is null) return;
        var line = $"{DateTime.Now:HH:mm:ss.fff} [{Environment.ProcessId}] {message}{Environment.NewLine}";
        lock (Lock)
        {
            try { File.AppendAllText(_file, line); } catch { /* logging skal aldri stoppe Revit */ }
        }
    }
}
