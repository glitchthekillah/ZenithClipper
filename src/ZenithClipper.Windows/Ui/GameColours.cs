using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithClipper.Windows.Ui;

/// <summary>Adaptive skin: reads the colour of the game in front (its icon's most vivid colour) and saves it, so the
/// panel, editor and save moment take on that game's colours. Runs when the panel opens over a game and when a clip
/// saves. ZenithClipper's own windows and the desktop are ignored, keeping the last game's colour.</summary>
static class GameColours
{
    [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint window, out uint process);

    public static void Refresh()
    {
        if (Theme.Look.Skin != Skins.Adaptive.Name) return;
        if (FromForeground() is not { } colour || colour == Theme.Look.GameColour) return;
        var look = Theme.Look with { GameColour = colour };
        try { look.Save(); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        Theme.ApplyAppearance(look);
    }

    static (byte R, byte G, byte B)? FromForeground()
    {
        try
        {
            nint window = GetForegroundWindow(); if (window == 0) return null;
            GetWindowThreadProcessId(window, out uint id);
            using var process = Process.GetProcessById((int)id);
            string name = process.ProcessName;
            if (name.StartsWith("ZenithClipper", StringComparison.OrdinalIgnoreCase) || name.StartsWith("zenithclipper", StringComparison.OrdinalIgnoreCase) || name is "explorer" or "ShellExperienceHost" or "SearchHost") return null;
            string? path = process.MainModule?.FileName; if (path is null) return null;
            using var icon = Icon.ExtractAssociatedIcon(path); if (icon is null) return null;
            using var bmp = icon.ToBitmap();
            return Vivid(bmp);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or IOException or NotSupportedException) { return null; }
    }

    /// <summary>The most saturated, reasonably bright colour in an image, weighted by how much of it there is.</summary>
    static (byte R, byte G, byte B)? Vivid(Bitmap bmp)
    {
        var buckets = new Dictionary<int, (double Score, long R, long G, long B, int N)>();
        for (int y = 0; y < bmp.Height; y++)
            for (int x = 0; x < bmp.Width; x++)
            {
                var c = bmp.GetPixel(x, y); if (c.A < 160) continue;
                float sat = c.GetSaturation(), bri = c.GetBrightness();
                if (sat < 0.35f || bri < 0.25f || bri > 0.85f) continue;
                int hue = (int)(c.GetHue() / 20);
                buckets.TryGetValue(hue, out var b);
                buckets[hue] = (b.Score + sat, b.R + c.R, b.G + c.G, b.B + c.B, b.N + 1);
            }
        if (buckets.Count == 0) return null;
        var best = buckets.Values.MaxBy(b => b.Score);
        return ((byte)(best.R / best.N), (byte)(best.G / best.N), (byte)(best.B / best.N));
    }
}
