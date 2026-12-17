using Fjaeremtools.Loader;
using Xunit;

namespace Fjaeremtools.Tests;

public class VersionFolderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "fjt-" + Guid.NewGuid().ToString("N"));

    private string Make(string name, bool complete = true)
    {
        var dir = Path.Combine(_root, name);
        Directory.CreateDirectory(dir);
        if (complete) File.WriteAllText(Path.Combine(dir, VersionFolders.AddinFileName), "");
        return dir;
    }

    [Fact]
    public void Pick_NewestComplete()
    {
        Make("20261201-100000_0.1.0-dev");
        var newest = Make("20261217-090000_0.1.0-dev");
        Make("20261218-000000_broken", complete: false);
        Assert.Equal(newest, VersionFolders.Pick(_root));
    }

    [Fact]
    public void Pick_HonoursPin()
    {
        var old = Make("20261201-100000_0.1.0");
        Make("20261217-090000_0.2.0");
        File.WriteAllText(Path.Combine(_root, VersionFolders.PinFileName), "20261201-100000_0.1.0\n");
        Assert.Equal(old, VersionFolders.Pick(_root));
    }

    [Fact]
    public void Pick_NoFolder_ReturnsNull() => Assert.Null(VersionFolders.Pick(_root));

    [Fact]
    public void CleanUp_KeepsNewestAndInUse()
    {
        var oldest = Make("20260101-000000_a");
        Make("20260201-000000_b");
        Make("20260301-000000_c");
        Make("20260401-000000_d");
        var gone = Make("20260115-000000_e");
        VersionFolders.CleanUp(_root, inUse: oldest, keep: 3);
        Assert.True(Directory.Exists(oldest));
        Assert.False(Directory.Exists(gone));
        Assert.Equal(4, Directory.GetDirectories(_root).Length);
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, true); } catch { }
    }
}
