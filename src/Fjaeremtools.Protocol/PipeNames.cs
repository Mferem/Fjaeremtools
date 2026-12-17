using System.Globalization;

namespace Fjaeremtools.Protocol;

/// <summary>En åpen Revit med addinen lastet, slik den ser ut fra pipenavnet.</summary>
public readonly record struct PipeSessionId(int RevitVersion, int ProcessId, string PipeName);

/// <summary>
/// Pipenavnet inneholder Revit-versjon og prosess-id, f.eks. "Fjaeremtools.Revit.2025.12345".
/// Da kan flere Revit-vinduer være åpne samtidig, og broen kan finne dem alle.
/// </summary>
public static class PipeNames
{
    public const string Prefix = "Fjaeremtools.Revit.";

    public static string For(int revitVersion, int processId) =>
        string.Create(CultureInfo.InvariantCulture, $"{Prefix}{revitVersion}.{processId}");

    public static bool TryParse(string pipeName, out PipeSessionId session)
    {
        session = default;
        if (!pipeName.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        var parts = pipeName[Prefix.Length..].Split('.');
        if (parts.Length != 2) return false;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var version)) return false;
        if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var pid)) return false;
        session = new PipeSessionId(version, pid, pipeName);
        return true;
    }

    /// <summary>Finner Fjaeremtools-pipene på denne maskinen.</summary>
    public static IReadOnlyList<PipeSessionId> FindLocal()
    {
        var result = new List<PipeSessionId>();
        foreach (var name in EnumeratePipeNames())
        {
            if (TryParse(name, out var s)) result.Add(s);
        }
        return result;
    }

    private static IEnumerable<string> EnumeratePipeNames()
    {
        string[] paths;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                // Windows viser alle named pipes som filer under \\.\pipe\.
                paths = Directory.GetFiles(@"\\.\pipe\", Prefix + "*");
            }
            else
            {
                // .NET på Linux/macOS lager pipen som en socket "CoreFxPipe_<navn>" i temp-mappen.
                paths = Directory.GetFiles(Path.GetTempPath(), "CoreFxPipe_" + Prefix + "*");
            }
        }
        catch (Exception)
        {
            yield break;
        }

        foreach (var path in paths)
        {
            var name = Path.GetFileName(path);
            if (name.StartsWith("CoreFxPipe_", StringComparison.Ordinal)) name = name["CoreFxPipe_".Length..];
            yield return name;
        }
    }
}
