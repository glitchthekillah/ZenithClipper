using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace ZenithClipper;

/// <summary>Finds app windows to record one app instead of the whole screen. An app is named by its process
/// name (no ".exe"), which survives restarts; its window handle doesn't.</summary>
[SupportedOSPlatform("windows")]
public static class CaptureWindows
{
    public sealed record AppWindow(string App, string Title, nint Window, int Width, int Height);

    /// <summary>Visible app windows, one per app (its biggest), biggest first. Hidden, tool and tiny windows are left out.</summary>
    public static List<AppWindow> List()
    {
        var best = new Dictionary<string, AppWindow>(StringComparer.OrdinalIgnoreCase);
        int self = Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || GetWindow(h, 4 /* GW_OWNER */) != 0) return true;
            if ((GetWindowLongPtrW(h, -20 /* GWL_EXSTYLE */) & 0x80 /* WS_EX_TOOLWINDOW */) != 0) return true;
            if (DwmGetWindowAttribute(h, 14 /* DWMWA_CLOAKED */, out int cloaked, 4) == 0 && cloaked != 0) return true;
            int len = GetWindowTextLengthW(h); if (len == 0) return true;
            GetWindowThreadProcessId(h, out uint pid); if (pid == self) return true;
            GetWindowRect(h, out var r); int w = r.Right - r.Left, ht = r.Bottom - r.Top;
            bool minimized = IsIconic(h);
            if (!minimized && (w < 160 || ht < 120)) return true;
            string app; try { using var p = Process.GetProcessById((int)pid); app = p.ProcessName; } catch { return true; }
            if (app.Equals("explorer", StringComparison.OrdinalIgnoreCase) || app.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase) || app.StartsWith("ZenithClipper", StringComparison.OrdinalIgnoreCase)) return true;
            var title = new StringBuilder(len + 1); GetWindowTextW(h, title, title.Capacity);
            var item = new AppWindow(app, title.ToString(), h, minimized ? 0 : w, minimized ? 0 : ht);
            if (!best.TryGetValue(app, out var have) || (long)item.Width * item.Height > (long)have.Width * have.Height) best[app] = item;
            return true;
        }, 0);
        return [.. best.Values.OrderByDescending(a => (long)a.Width * a.Height)];
    }

    /// <summary>The window to record for an app, or 0 when it isn't open.</summary>
    public static nint Find(string app) =>
        string.IsNullOrWhiteSpace(app) ? 0 : List().FirstOrDefault(a => a.App.Equals(app, StringComparison.OrdinalIgnoreCase))?.Window ?? 0;

    public static bool Alive(nint window) => window != 0 && IsWindow(window);

    delegate bool EnumProc(nint h, nint l);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, nint l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] static extern nint GetWindow(nint h, uint cmd);
    [DllImport("user32.dll")] static extern nint GetWindowLongPtrW(nint h, int index);
    [DllImport("user32.dll")] static extern int GetWindowTextLengthW(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(nint h, StringBuilder text, int max);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int attr, out int value, int size);
}
