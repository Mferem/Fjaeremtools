namespace Fjaeremtools.Loader;

/// <summary>
/// Velger hvilken versjonsmappe som skal lastes. Ingen Revit-referanse, så den kan testes.
/// Mappenavn starter med et tidsstempel (yyyyMMdd-HHmmss), så nyeste er størst ved vanlig sortering.
/// Finnes "pinned.txt" med et mappenavn, brukes den mappen i stedet (for å gå tilbake til en eldre versjon).
/// </summary>
internal static class VersionFolders
{
    public const string AddinFileName = "Fjaeremtools.Addin.dll";
    public const string PinFileName = "pinned.txt";

    public static string Root(string revitVersion) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Fjaeremtools", "Revit" + revitVersion, "versions");

    public static string? Pick(string root)
    {
        if (!Directory.Exists(root)) return null;

        var pinFile = Path.Combine(root, PinFileName);
        if (File.Exists(pinFile))
        {
            var pinned = File.ReadAllText(pinFile).Trim();
            if (pinned.Length > 0)
            {
                var dir = Path.Combine(root, pinned);
                if (IsComplete(dir)) return dir;
            }
        }

        return Candidates(root).FirstOrDefault();
    }

    /// <summary>Sletter gamle versjoner, men beholder de nyeste. Låste mapper hoppes over.</summary>
    public static void CleanUp(string root, string inUse, int keep = 3)
    {
        foreach (var dir in Candidates(root).Skip(keep))
        {
            if (string.Equals(dir, inUse, StringComparison.OrdinalIgnoreCase)) continue;
            try { Directory.Delete(dir, recursive: true); } catch { /* i bruk av et annet Revit-vindu */ }
        }
    }

    private static IEnumerable<string> Candidates(string root) =>
        Directory.GetDirectories(root)
            .Where(IsComplete)
            .OrderByDescending(d => Path.GetFileName(d), StringComparer.Ordinal);

    private static bool IsComplete(string dir) => File.Exists(Path.Combine(dir, AddinFileName));
}
