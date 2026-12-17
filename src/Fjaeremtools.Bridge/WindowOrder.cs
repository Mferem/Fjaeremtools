using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Fjaeremtools.Bridge;

/// <summary>
/// Finner hvilket Revit-vindu som sist var aktivt. Windows lister toppvinduer i z-rekkefølge
/// (øverst først), så det første Revit-vinduet vi treffer er det brukeren sist jobbet i.
/// </summary>
[SupportedOSPlatform("windows")]
internal static class WindowOrder
{
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    public static int? TopmostOf(IReadOnlyCollection<int> processIds)
    {
        int? found = null;
        EnumWindows((hWnd, _) =>
        {
            if (!IsWindowVisible(hWnd)) return true;
            GetWindowThreadProcessId(hWnd, out var pid);
            if (processIds.Contains((int)pid))
            {
                found = (int)pid;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
