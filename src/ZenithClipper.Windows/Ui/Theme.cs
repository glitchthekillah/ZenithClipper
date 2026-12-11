using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ZenithClipper.Windows.Ui;
using Control = System.Windows.Forms.Control;

/// <summary>ZenithClipper neutral grey and orange-red palette, type scale and drawing helpers shared by the controls panel and the editor.</summary>
static class Theme
{
    // Graphite is the base palette; Appearance (Settings > Appearance) re-tints the neutrals and swaps the accent.
    // Fields, not constants, so a change repaints live (see ApplyAppearance).
    public static Color Bg = Color.FromArgb(19, 20, 22);
    public static Color Surface = Color.FromArgb(22, 23, 26);
    public static Color Raised = Color.FromArgb(29, 31, 35);
    public static Color Hover = Color.FromArgb(37, 40, 45);
    public static Color Line = Color.FromArgb(42, 45, 51);
    public static Color Divider = Color.FromArgb(36, 38, 43);
    public static Color Text = Color.FromArgb(232, 233, 236);
    public static Color Muted = Color.FromArgb(154, 158, 168);
    public static Color Faint = Color.FromArgb(107, 111, 120);
    /// <summary>The active Supporter Pack skin, or null for the free Ember look.</summary>
    public static SkinSpec? Skin { get; private set; }
    /// <summary>Skin signature colours (Netrunner: cyan and red glitch channels). Accent when no skin is active.</summary>
    public static Color Alt = Color.FromArgb(255, 107, 74), Alt2 = Color.FromArgb(255, 107, 74);
    public static Color Accent = Color.FromArgb(255, 107, 74);
    public static Color AccentEnd = Color.FromArgb(255, 107, 74);
    public static readonly Color Live = Color.FromArgb(240, 72, 72);
    public static readonly Color Ok = Color.FromArgb(62, 207, 142);
    public static readonly Color Warn = Color.FromArgb(245, 165, 36);

    public static readonly Color Violet = Color.FromArgb(201, 204, 211);
    public static readonly Color Blue = Color.FromArgb(201, 204, 211);
    /// <summary>Selected segment fill in segmented controls.</summary>
    public static Color Selected = Color.FromArgb(46, 49, 55);
    /// <summary>Text on accent-filled buttons: dark ink on light accents, white on dark ones.</summary>
    public static Color Ink = Color.FromArgb(26, 13, 8);
    public static Appearance Look { get; private set; } = new();

    /// <summary>Points the palette at an appearance. Returns old→new colour pairs so already-built controls can be re-tinted.</summary>
    public static Dictionary<Color, Color> ApplyAppearance(Appearance look)
    {
        Look = look;
        var before = new[] { Bg, Surface, Raised, Hover, Line, Divider, Selected, Accent, Text, Muted, Faint };
        Color N(byte r, byte g, byte b) { var (nr, ng, nb) = look.Neutral(r, g, b); return Color.FromArgb(nr, ng, nb); }
        static Color C((byte R, byte G, byte B) c) => Color.FromArgb(c.R, c.G, c.B);
        Skin = look.SkinSpec;
        if (Skin is { } s)
        {
            Bg = C(s.Bg); Surface = C(s.Surface); Raised = C(s.Raised); Hover = C(s.Hover); Line = C(s.Line); Divider = C(s.Divider); Selected = C(s.Selected);
            Text = C(s.Text); Muted = C(s.Muted); Faint = C(s.Faint); Accent = C(s.Accent); AccentEnd = C(s.AccentEnd); Ink = C(s.Ink); Alt = C(s.Alt); Alt2 = C(s.Alt2);
        }
        else
        {
            Bg = N(19, 20, 22); Surface = N(22, 23, 26); Raised = N(29, 31, 35); Hover = N(37, 40, 45); Line = N(42, 45, 51); Divider = N(36, 38, 43); Selected = N(46, 49, 55);
            Text = Color.FromArgb(232, 233, 236); Muted = Color.FromArgb(154, 158, 168); Faint = Color.FromArgb(107, 111, 120);
            var (ar, ag, ab) = look.AccentRgb; Accent = AccentEnd = Alt = Alt2 = Color.FromArgb(ar, ag, ab);
            var (ir, ig, ib) = look.InkRgb; Ink = Color.FromArgb(ir, ig, ib);
        }
        var after = new[] { Bg, Surface, Raised, Hover, Line, Divider, Selected, Accent, Text, Muted, Faint };
        var map = new Dictionary<Color, Color>();
        for (int i = 0; i < before.Length; i++) if (before[i].ToArgb() != after[i].ToArgb()) map[Color.FromArgb(before[i].ToArgb())] = after[i];
        return map;
    }
    /// <summary>Re-tints BackColor/ForeColor on a built control tree and repaints it.</summary>
    public static void Retint(Control root, Dictionary<Color, Color> map)
    {
        void Walk(Control c)
        {
            if (map.TryGetValue(Color.FromArgb(c.BackColor.ToArgb()), out var b)) c.BackColor = b;
            if (map.TryGetValue(Color.FromArgb(c.ForeColor.ToArgb()), out var f)) c.ForeColor = f;
            foreach (Control child in c.Controls) Walk(child);
        }
        Walk(root); root.Invalidate(true);
        if (root is Form form && form.IsHandleCreated) Native.StyleWindow(form);
    }

    public static readonly float Scale;
    static readonly string TextFamily, DisplayFamily, IconFamily, MonoFamily;
    public static readonly Font Body, Small, Strong, Title, Hero, Mono, Caption, Display, Heading;

    static Theme()
    {
        PanelStartupProbe.Mark("theme_start");
        ApplyAppearance(Appearance.Load());
        using (var g = Graphics.FromHwnd(0)) Scale = g.DpiX / 96f;
        using var fonts = new InstalledFontCollection();
        var names = fonts.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        TextFamily = names.Contains("Segoe UI Variable Text") ? "Segoe UI Variable Text" : "Segoe UI";
        DisplayFamily = names.Contains("Segoe UI Variable Display") ? "Segoe UI Variable Display" : "Segoe UI";
        IconFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
        MonoFamily = names.Contains("Cascadia Mono") ? "Cascadia Mono" : "Consolas";
        // A skin's fonts ship as .ttf files under fonts/: registered privately so GDI (TextRenderer) can draw them and
        // loaded into a private collection so GDI+ can build Font objects from them. Fonts are picked at startup.
        if (Skin is { } skin && LoadSkinFonts(skin))
        {
            if (skin.TextFont is { } t && skinFamilies.ContainsKey(t)) TextFamily = t;
            if (skin.DisplayFont is { } d && skinFamilies.ContainsKey(d)) DisplayFamily = d;
            if (skin.MonoFont is { } m && skinFamilies.ContainsKey(m)) MonoFamily = m;
        }
        PanelStartupProbe.Mark("font_families_ready");
        Body = F(TextFamily, 9.75f);
        Small = F(TextFamily, 8.5f);
        Caption = F(TextFamily, 8f);
        Strong = F(TextFamily, 9.75f, FontStyle.Bold);
        Title = F(DisplayFamily, 10.5f, FontStyle.Bold);
        Hero = F(DisplayFamily, 10.5f, FontStyle.Bold);
        Mono = F(MonoFamily, 8.5f);
        Display = F(DisplayFamily, 24f, FontStyle.Bold);
        Heading = F(DisplayFamily, 15f, FontStyle.Bold);
        PanelStartupProbe.Mark("theme_ready");
    }

    static readonly System.Drawing.Text.PrivateFontCollection skinFonts = new();
    static readonly Dictionary<string, FontFamily> skinFamilies = new(StringComparer.OrdinalIgnoreCase);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern int AddFontResourceEx(string file, uint flags, nint reserved);
    static bool LoadSkinFonts(SkinSpec skin)
    {
        try
        {
            string dir = Path.Combine(AppContext.BaseDirectory, "fonts");
            foreach (var file in skin.FontFiles)
            {
                string path = Path.Combine(dir, file);
                if (!File.Exists(path)) continue;
                AddFontResourceEx(path, 0x10 /* FR_PRIVATE */, 0);
                skinFonts.AddFontFile(path);
            }
            foreach (var family in skinFonts.Families) skinFamilies[family.Name] = family;
            return skinFamilies.Count > 0;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or ExternalException) { return false; }
    }
    /// <summary>A font from a skin's bundled family when there is one, otherwise from the installed fonts.</summary>
    static Font F(string family, float size, FontStyle style = FontStyle.Regular)
    {
        if (skinFamilies.TryGetValue(family, out var f))
        {
            var use = f.IsStyleAvailable(style) ? style : FontStyle.Regular;
            return new Font(f, size, use);
        }
        return new Font(family, size, style);
    }

    public static int S(int value) => (int)Math.Round(value * Scale);
    public static float S(float value) => value * Scale;
    static readonly Dictionary<float, Font> icons = [];
    public static Font Icon(float size)
    {
        if (!icons.TryGetValue(size, out var font)) icons[size] = font = new Font(IconFamily, size);
        return font;
    }

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }
    public static Color Alpha(Color c, int alpha) => Color.FromArgb(alpha, c);
    /// <summary>First opaque background up the parent chain, for clearing custom-painted controls.</summary>
    public static Color Solid(Control? c)
    {
        for (; c != null; c = c.Parent) if (c.BackColor.A == 255) return c.BackColor;
        return Bg;
    }

    public static void Prep(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }
    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { path.AddRectangle(r); return path; }
        switch (Skin?.Corners)
        {
            case SkinCorners.Chamfer:
            {
                // Cut top-right and bottom-left corners, the Netrunner silhouette; the cut grows with the requested radius.
                float c = Math.Min(d * 0.9f, Math.Min(r.Width, r.Height) / 2);
                path.AddPolygon([new PointF(r.X, r.Y), new PointF(r.Right - c, r.Y), new PointF(r.Right, r.Y + c), new PointF(r.Right, r.Bottom), new PointF(r.X + c, r.Bottom), new PointF(r.X, r.Bottom - c)]);
                return path;
            }
            case SkinCorners.Square: path.AddRectangle(r); return path; // brutalist: hard edges only
            case SkinCorners.Slant:
            {
                // A forward-leaning parallelogram, capped so tall panels don't lean too far.
                float k = Math.Min(Math.Min(d * 0.7f, r.Height * 0.35f), r.Width / 6);
                path.AddPolygon([new PointF(r.X + k, r.Y), new PointF(r.Right, r.Y), new PointF(r.Right - k, r.Bottom), new PointF(r.X, r.Bottom)]);
                return path;
            }
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
    public static void Fill(Graphics g, RectangleF r, float radius, Color color)
    {
        using var path = Round(r, radius); using var brush = new SolidBrush(color); g.FillPath(brush, path);
    }
    public static void Fill(Graphics g, RectangleF r, float radius, Brush brush)
    {
        using var path = Round(r, radius); g.FillPath(brush, path);
    }
    public static void Stroke(Graphics g, RectangleF r, float radius, Color color, float width = 1)
    {
        r.Inflate(-width / 2, -width / 2);
        using var path = Round(r, radius); using var pen = new Pen(color, width); g.DrawPath(pen, path);
    }
    /// <summary>ZenithClipper's flat orange-red primary fill (kept as a brush so existing callers stay unchanged).</summary>
    public static LinearGradientBrush AccentBrush(RectangleF r, int alpha = 255) =>
        new(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Alpha(Accent, alpha), Alpha(AccentEnd, alpha), 35f);
    /// <summary>One-pixel horizontal divider used between rail sections and setting rows.</summary>
    public static void HLine(Graphics g, int x1, int x2, int y) { using var pen = new Pen(Divider); g.DrawLine(pen, x1, y, x2, y); }

    /// <summary>The ZenithClipper orb: an orange-red sphere with a thin grey rim.</summary>
    public static void Orb(Graphics g, RectangleF r)
    {
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(r);
            using var b = new PathGradientBrush(path) { CenterPoint = new PointF(r.X + r.Width * 0.34f, r.Y + r.Height * 0.28f) };
            b.InterpolationColors = new ColorBlend
            {
                Colors = [Mix(Accent, Color.Black, .65f), Mix(Accent, Color.Black, .12f), Mix(Accent, Color.White, .16f), Mix(Accent, Color.White, .75f)],
                Positions = [0f, 0.3f, 0.68f, 1f],
            };
            g.FillEllipse(b, r);
        }
        using var rim = new Pen(Color.FromArgb(58, 61, 68), Math.Max(1f, r.Width / 22f));
        g.DrawEllipse(rim, RectangleF.Inflate(r, 0.5f, 0.5f));
    }

    const TextFormatFlags Base = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
    public static void Label(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left) =>
        TextRenderer.DrawText(g, text, font, r, color, Base | flags);
    /// <summary>Big display text. Under a glitch skin (Netrunner) it is drawn with split red/cyan channels.</summary>
    public static void Headline(Graphics g, string text, Font font, Color color, Rectangle r, TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left)
    {
        int o = Math.Max(1, S(2));
        switch (Skin?.Style)
        {
            case SkinStyle.Netrunner:
                Label(g, text, font, Alpha(Alt2, 200), new Rectangle(r.X - o, r.Y, r.Width, r.Height), flags);
                Label(g, text, font, Alpha(Alt, 200), new Rectangle(r.X + o, r.Y, r.Width, r.Height), flags);
                break;
            case SkinStyle.Fighter: // hard drop shadow in fighter red, like a title card
                Label(g, text, font, Alt, new Rectangle(r.X + o * 2, r.Y + o * 2, r.Width, r.Height), flags);
                break;
            case SkinStyle.Rebel:
                Label(g, text, font, Accent, new Rectangle(r.X + o * 2, r.Y + o, r.Width, r.Height), flags);
                break;
            case SkinStyle.Acid: // acid underline block under the figure
                Label(g, text, font, Alpha(Alt, 160), new Rectangle(r.X + o, r.Y + o, r.Width, r.Height), flags);
                break;
            case SkinStyle.Adaptive:
                Label(g, text, font, Alpha(Accent, 120), new Rectangle(r.X, r.Y + o, r.Width, r.Height), flags);
                break;
        }
        Label(g, text, font, color, r, flags);
    }

    /// <summary>Animated skin backdrop behind a container's children: CRT scanlines and slow-moving scan bars.
    /// Returns false when the active skin has none (Ember), so callers clear to their plain colour.</summary>
    public static bool Backdrop(Graphics g, Rectangle r)
    {
        if (Skin is not { } skin) return false;
        g.Clear(Bg);
        double t = Look.ReduceMotion ? 0 : BackdropClock.Elapsed.TotalSeconds; int h = Math.Max(1, r.Height), w = Math.Max(1, r.Width);
        switch (skin.Style)
        {
            case SkinStyle.Netrunner:
            {
                using (var scan = new Pen(Color.FromArgb(10, 255, 255, 255))) for (int y = r.Top - r.Top % 3; y < r.Bottom; y += 3) g.DrawLine(scan, r.Left, y, r.Right, y);
                int y1 = (int)(t * S(90) % (h + S(80))) - S(40), y2 = (int)((t * S(37) + h / 2.0) % (h + S(120))) - S(60);
                using (var glow = new LinearGradientBrush(new Rectangle(r.Left, y1 - S(24), w, S(48)), Color.Transparent, Alpha(Alt, 40), 90f) { WrapMode = WrapMode.TileFlipY })
                    g.FillRectangle(glow, r.Left, y1 - S(24), r.Width, S(24));
                using (var bar = new SolidBrush(Alpha(Alt, 110))) g.FillRectangle(bar, r.Left, y1, r.Width, Math.Max(1, S(2)));
                using (var band = new SolidBrush(Alpha(Alt2, 22))) g.FillRectangle(band, r.Left, y2, r.Width, S(18));
                break;
            }
            case SkinStyle.Acid:
            {
                // Technical grid plus a slow barcode strip drifting sideways.
                using (var grid = new Pen(Color.FromArgb(14, 255, 255, 255))) { for (int x = 0; x < w; x += S(24)) g.DrawLine(grid, x, r.Top, x, r.Bottom); for (int y = 0; y < h; y += S(24)) g.DrawLine(grid, r.Left, y, r.Right, y); }
                int y0 = (int)(t * S(26) % (h + S(40))) - S(20);
                using var bars = new SolidBrush(Alpha(Accent, 60)); var rnd = new Random(3);
                for (int x = -(int)(t * S(40) % S(64)); x < w; ) { int bw = rnd.Next(1, 4) * Math.Max(1, S(2)); g.FillRectangle(bars, x, y0, bw, S(14)); x += bw + rnd.Next(1, 4) * Math.Max(1, S(2)); }
                break;
            }
            case SkinStyle.Fighter:
            {
                // Diagonal speed lines streaming past.
                using var pen = new Pen(Color.FromArgb(16, 255, 255, 255), S(2f));
                int step = S(38), shift = (int)(t * S(160) % step);
                for (int x = -h + shift; x < w + h; x += step) g.DrawLine(pen, x, r.Bottom, x + h / 2, r.Top);
                break;
            }
            case SkinStyle.Rebel:
            {
                // A tilted black band sweeping slowly down the red.
                int y = (int)(t * S(30) % (h + S(200))) - S(100);
                using var band = new SolidBrush(Color.FromArgb(70, Accent));
                g.FillPolygon(band, [new Point(r.Left, y + S(60)), new Point(r.Right, y), new Point(r.Right, y + S(46)), new Point(r.Left, y + S(106))]);
                break;
            }
            case SkinStyle.Adaptive:
            {
                // A soft glow of the game colour drifting across.
                float cx = (float)(w * (0.5 + 0.4 * Math.Sin(t * 0.25))), cy = (float)(h * (0.4 + 0.3 * Math.Cos(t * 0.19)));
                using var path = new GraphicsPath(); path.AddEllipse(cx - S(260), cy - S(260), S(520), S(520));
                using var glow = new PathGradientBrush(path) { CenterColor = Alpha(Accent, 38), SurroundColors = [Color.Transparent] };
                g.FillPath(glow, path);
                break;
            }
        }
        return true;
    }
    public static readonly System.Diagnostics.Stopwatch BackdropClock = System.Diagnostics.Stopwatch.StartNew();

    public static void Wrap(Graphics g, string text, Font font, Color color, Rectangle r) =>
        TextRenderer.DrawText(g, text, font, r, color, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    public static Size Measure(string text, Font font) => TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
    public static int WrapHeight(string text, Font font, int width) =>
        TextRenderer.MeasureText(text, font, new Size(Math.Max(1, width), int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak).Height;
    public static void Glyph(Graphics g, string glyph, float size, Color color, Rectangle r) =>
        TextRenderer.DrawText(g, glyph, Icon(size), r, color, TextFormatFlags.NoPadding | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

    public static string Duration(double seconds, bool fraction = false)
    {
        if (!double.IsFinite(seconds) || seconds < 0) seconds = 0;
        var t = TimeSpan.FromSeconds(seconds);
        string main = t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        return fraction ? main + "." + (t.Milliseconds / 10).ToString("00", System.Globalization.CultureInfo.InvariantCulture) : main;
    }
    /// <summary>A length in words ("2 minutes", "1 hour 30 minutes") so it can't be mistaken for a time of day.</summary>
    public static string Words(double seconds)
    {
        int s = (int)Math.Round(Math.Max(0, seconds)), h = s / 3600, m = s % 3600 / 60, sec = s % 60;
        static string U(int n, string unit) => n == 1 ? $"1 {unit}" : $"{n} {unit}s";
        var parts = new List<string>(); if (h > 0) parts.Add(U(h, "hour")); if (m > 0) parts.Add(U(m, "minute")); if (sec > 0 && h == 0) parts.Add(U(sec, "second"));
        return parts.Count == 0 ? "0 seconds" : string.Join(" ", parts);
    }
    public static string Span(int seconds) => seconds switch
    {
        < 60 => $"{seconds}s",
        < 3600 when seconds % 60 == 0 => $"{seconds / 60}m",
        < 3600 => $"{seconds / 60}m {seconds % 60}s",
        _ when seconds % 3600 == 0 => $"{seconds / 3600}h",
        _ => $"{seconds / 3600}h {seconds % 3600 / 60}m",
    };
    public static string Bytes(double bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (1L << 20):0} MB",
        _ => $"{bytes / 1024:0} KB",
    };
}

/// <summary>Segoe Fluent / MDL2 glyph code points.</summary>
static class Glyphs
{
    public const string Record = "", Video = "", Settings = "", Close = "", Folder = "",
        Cut = "", Play = "", Pause = "", Volume = "", Mute = "", Back = "",
        Add = "", Delete = "", Crop = "", Speed = "", Export = "", Monitor = "",
        Keyboard = "", Storage = "", Info = "", Warning = "", Check = "", Refresh = "",
        Search = "", Speakers = "", Rename = "", Open = "", Library = "", Previous = "",
        Next = "", Resize = "", Music = "", Power = "", Clock = "", Palette = "", Bracket = "";
}

static class Native
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(nint hwnd, string? app, string? idList);
    [DllImport("user32.dll")] static extern bool ReleaseCapture();
    [DllImport("user32.dll")] static extern nint SendMessageW(nint hwnd, int message, nint wParam, nint lParam);

    static int ColorRef(Color c) => c.R | c.G << 8 | c.B << 16;
    /// <summary>Dark title bar, Zenith caption colour and rounded Windows 11 corners. Older systems ignore unsupported attributes.</summary>
    public static void StyleWindow(Form form, bool rounded = true)
    {
        int on = 1; DwmSetWindowAttribute(form.Handle, 20, ref on, 4);
        int caption = ColorRef(Theme.Bg); DwmSetWindowAttribute(form.Handle, 35, ref caption, 4);
        int text = ColorRef(Theme.Text); DwmSetWindowAttribute(form.Handle, 36, ref text, 4);
        int border = ColorRef(Theme.Line); DwmSetWindowAttribute(form.Handle, 34, ref border, 4);
        int corner = rounded ? 2 : 1; DwmSetWindowAttribute(form.Handle, 33, ref corner, 4);
    }
    public static void DarkScrollbars(Control control)
    {
        if (control.IsHandleCreated) SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
        else control.HandleCreated += (_, _) => SetWindowTheme(control.Handle, "DarkMode_Explorer", null);
    }
    public static void DragWindow(Form form)
    {
        ReleaseCapture(); SendMessageW(form.Handle, 0xA1, 2, 0);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct FileOperation
    {
        public nint Window; public uint Function; public string From; public string? To; public ushort Flags; public int Aborted; public nint Mappings; public string? Title;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperationW(ref FileOperation operation);
    /// <summary>Moves a file to the Recycle Bin so a deleted clip can still be restored.</summary>
    public static bool Recycle(string path, nint owner)
    {
        var op = new FileOperation { Window = owner, Function = 3, From = path + "\0\0", Flags = 0x0040 | 0x0010 | 0x0400 };
        return SHFileOperationW(ref op) == 0 && op.Aborted == 0;
    }
}
