using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ZenithClipper.Windows.Ui;

/// <summary>A skin's moment when a clip saves: a short, click-through, never-focused band near the top of the
/// screen that plays the skin's save animation and closes itself. Launched by the engine with
/// --skin-moment save &lt;seconds&gt;, so it shows for hotkey clips in-game too.</summary>
sealed class SaveMoment : Form
{
    const int DurationMs = 1100;
    readonly System.Windows.Forms.Timer tick = new() { Interval = 15 };
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly Random rnd = new();
    readonly string length, sub;
    readonly Font big, small;
    readonly SkinStyle style;
    readonly Point home;

    public SaveMoment(double seconds)
    {
        GameColours.Refresh();
        style = Theme.Skin?.Style ?? SkinStyle.Netrunner;
        length = Theme.Duration(seconds);
        sub = style switch
        {
            SkinStyle.Netrunner => $"WRITE OK  //  {length}  //  {DateTime.Now:HH:mm:ss}",
            SkinStyle.Acid => $"WRITE COMPLETE / {length} / {DateTime.Now:HH:mm:ss}",
            SkinStyle.Fighter => $"{length} CLIP",
            SkinStyle.Rebel => $"{length} · {DateTime.Now:HH:mm}",
            _ => $"{length}  ·  {DateTime.Now:HH:mm}",
        };
        float bigSize = style switch { SkinStyle.Fighter => 54f, SkinStyle.Rebel => 52f, SkinStyle.Acid => 40f, _ => 40f };
        big = new Font(Theme.Display.FontFamily, bigSize, Theme.Display.FontFamily.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular);
        small = new Font(Theme.Mono.FontFamily, 11f);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
        BackColor = Color.Black; DoubleBuffered = true;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        Size = new Size(Theme.S(760), Theme.S(180));
        home = new Point(screen.X + (screen.Width - Width) / 2, screen.Y + (int)(screen.Height * 0.14));
        Location = home;
        if (style is SkinStyle.Netrunner or SkinStyle.Fighter or SkinStyle.Rebel)
            using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), Theme.S(18))) Region = new Region(path);
        tick.Tick += (_, _) =>
        {
            double t = clock.ElapsedMilliseconds / (double)DurationMs;
            if (t >= 1) { tick.Stop(); Close(); return; }
            Opacity = t < 0.08 ? t / 0.08 : t > 0.78 ? Math.Max(0, (1 - t) / 0.22) : 1;
            // Fighter: screen shake on impact.
            Location = style == SkinStyle.Fighter && t is > 0.12 and < 0.32 ? new Point(home.X + rnd.Next(-Theme.S(9), Theme.S(9)), home.Y + rnd.Next(-Theme.S(6), Theme.S(6))) : home;
            Invalidate();
        };
        tick.Start();
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x8 | 0x80 | 0x20 | 0x80000 | 0x8000000; // topmost, tool window, click-through, layered, no-activate
            return cp;
        }
    }

    protected override void OnPaint(PaintEventArgs e) => Draw(e.Graphics, ClientRectangle, clock.ElapsedMilliseconds / (double)DurationMs);

    /// <summary>Renders frames of the animation to PNGs (dev check: --skin-moment-frames &lt;folder&gt;).</summary>
    public static void Frames(string folder)
    {
        Directory.CreateDirectory(folder);
        using var moment = new SaveMoment(30);
        foreach (var t in new[] { 0.06, 0.15, 0.24, 0.45, 0.7 })
        {
            using var bmp = new Bitmap(moment.Width, moment.Height);
            using (var g = Graphics.FromImage(bmp)) moment.Draw(g, new Rectangle(0, 0, bmp.Width, bmp.Height), t);
            bmp.Save(Path.Combine(folder, $"moment-{(int)(t * 100):00}.png"));
        }
    }

    static readonly StringFormat Center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    static RectangleF Offset(RectangleF r, float dx, float dy) { r.Offset(dx, dy); return r; }

    void Draw(Graphics g, Rectangle r, double t)
    {
        Theme.Prep(g); g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        switch (style)
        {
            case SkinStyle.Acid: DrawAcid(g, r, t); break;
            case SkinStyle.Fighter: DrawFighter(g, r, t); break;
            case SkinStyle.Rebel: DrawRebel(g, r, t); break;
            case SkinStyle.Adaptive: DrawAdaptive(g, r, t); break;
            default: DrawNetrunner(g, r, t); break;
        }
    }

    void DrawNetrunner(Graphics g, Rectangle r, double t)
    {
        g.Clear(Color.FromArgb(4, 4, 8));
        using (var scan = new Pen(Color.FromArgb(18, 255, 255, 255))) for (int y = 0; y < r.Height; y += 3) g.DrawLine(scan, 0, y, r.Width, y);
        bool tearing = t < 0.3;
        float split = tearing ? Theme.S(14f) : (float)Math.Max(Theme.S(2f), Theme.S(10f) * (1 - (t - 0.3) / 0.35));
        if (tearing)
            for (int i = 0; i < 6; i++)
            {
                int h = rnd.Next(Theme.S(6), Theme.S(28)), y = rnd.Next(0, r.Height - h), x = rnd.Next(-Theme.S(40), Theme.S(40));
                using var b = new SolidBrush(Color.FromArgb(70, i % 2 == 0 ? Theme.Alt : Theme.Alt2));
                g.FillRectangle(b, x, y, r.Width, h);
            }
        var textBox = new RectangleF(0, Theme.S(18), r.Width, r.Height * 0.62f);
        float jitter = tearing ? rnd.Next(-Theme.S(10), Theme.S(10)) : 0;
        using (var red = new SolidBrush(Color.FromArgb(220, Theme.Alt2))) g.DrawString("CLIP SAVED", big, red, Offset(textBox, -split + jitter, 0), Center);
        using (var cyan = new SolidBrush(Color.FromArgb(220, Theme.Alt))) g.DrawString("CLIP SAVED", big, cyan, Offset(textBox, split + jitter, 0), Center);
        using (var white = new SolidBrush(Theme.Text)) g.DrawString("CLIP SAVED", big, white, Offset(textBox, jitter, 0), Center);
        if (tearing)
        {
            int y = rnd.Next(Theme.S(30), Theme.S(110));
            using var b = new SolidBrush(Color.FromArgb(150, Theme.Bg));
            g.FillRectangle(b, rnd.Next(-Theme.S(30), Theme.S(30)), y, r.Width, Theme.S(16));
        }
        using (var acc = new SolidBrush(Theme.Accent)) g.DrawString(sub, small, acc, new RectangleF(0, r.Height * 0.66f, r.Width, r.Height * 0.2f), Center);
        using (var rule = new SolidBrush(Theme.Alt)) g.FillRectangle(rule, 0, r.Height - Theme.S(4), (float)(r.Width * Math.Min(1, t / 0.6)), Theme.S(4));
        Theme.Stroke(g, new RectangleF(0, 0, r.Width, r.Height), Theme.S(18), Theme.Alt2, Theme.S(2f));
    }

    /// <summary>Acid: a hot-pink band slams in from the side with "CLIP SAVED" scrolling through it.</summary>
    void DrawAcid(Graphics g, Rectangle r, double t)
    {
        g.Clear(Color.FromArgb(10, 10, 10));
        float slam = (float)Math.Min(1, t / 0.12);
        float bandX = (1 - slam) * -r.Width;
        var band = new RectangleF(bandX, Theme.S(18), r.Width, r.Height * 0.62f);
        using (var pink = new SolidBrush(Theme.Alt)) g.FillRectangle(pink, band);
        g.SetClip(band);
        string run = "CLIP SAVED  ✕  CLIP SAVED  ✕  CLIP SAVED  ✕  CLIP SAVED  ✕  ";
        float shift = (float)(t * Theme.S(520));
        using (var ink = new SolidBrush(Color.FromArgb(10, 10, 10)))
            g.DrawString(run, big, ink, new PointF(band.X - shift, band.Y + band.Height / 2 - big.GetHeight(g) / 2));
        g.ResetClip();
        // Barcode and spec text along the bottom in acid green.
        using (var acid = new SolidBrush(Theme.Accent))
        {
            var rb = new Random(9); float x = Theme.S(14);
            while (x < r.Width * 0.3f) { float bw = rb.Next(1, 4) * Theme.S(2f); g.FillRectangle(acid, x, r.Height - Theme.S(32), bw, Theme.S(20)); x += bw + rb.Next(1, 3) * Theme.S(2f); }
            if ((int)(t * 8) % 2 == 0) g.DrawString(sub, small, acid, new PointF(r.Width * 0.34f, r.Height - Theme.S(30)));
        }
    }

    /// <summary>Fighter: freeze, speed lines burst in, "CLIPPED!" slams on with a hard shadow and screen shake.</summary>
    void DrawFighter(Graphics g, Rectangle r, double t)
    {
        using (var bg = new LinearGradientBrush(r, Color.FromArgb(255, 207, 46), Color.FromArgb(255, 150, 0), 90f)) g.FillRectangle(bg, r);
        var mid = new PointF(r.Width / 2f, r.Height / 2f);
        using (var lines = new Pen(Color.FromArgb(120, 255, 255, 255), Theme.S(3f)))
            for (int i = 0; i < 28; i++)
            {
                double a = i / 28.0 * Math.PI * 2 + t * 0.6; float r0 = Theme.S(140f), r1 = Theme.S(520f);
                g.DrawLine(lines, mid.X + (float)Math.Cos(a) * r0, mid.Y + (float)Math.Sin(a) * r0 * .5f, mid.X + (float)Math.Cos(a) * r1, mid.Y + (float)Math.Sin(a) * r1 * .5f);
            }
        float scale = t < 0.12 ? (float)(1.8 - t / 0.12 * 0.8) : t < 0.2 ? (float)(1 + (0.2 - t) * 1.2) : 1;
        var state = g.Save();
        g.TranslateTransform(mid.X, mid.Y - Theme.S(8)); g.ScaleTransform(scale, scale); g.TranslateTransform(-mid.X, -(mid.Y - Theme.S(8)));
        var box = new RectangleF(0, 0, r.Width, r.Height * 0.8f);
        using (var path = new GraphicsPath())
        {
            path.AddString("CLIPPED!", big.FontFamily, (int)big.Style, g.DpiY * big.SizeInPoints / 72f, box, Center);
            using (var m = new Matrix()) { m.Translate(Theme.S(7f), Theme.S(7f)); using var shadow = (GraphicsPath)path.Clone(); shadow.Transform(m); using var red = new SolidBrush(Theme.Alt); g.FillPath(red, shadow); }
            using var outline = new Pen(Color.Black, Theme.S(7f)) { LineJoin = LineJoin.Round };
            g.DrawPath(outline, path);
            using var white = new SolidBrush(Color.White); g.FillPath(white, path);
        }
        g.Restore(state);
        using (var black = new SolidBrush(Color.Black)) g.DrawString(sub, small, black, new RectangleF(0, r.Height * 0.74f, r.Width, r.Height * 0.2f), Center);
        Theme.Stroke(g, new RectangleF(0, 0, r.Width, r.Height), Theme.S(18), Color.White, Theme.S(4f));
    }

    /// <summary>Rebel Menu: a black slash cuts across the red and "CLIP SAVED" stamps in at an angle.</summary>
    void DrawRebel(Graphics g, Rectangle r, double t)
    {
        g.Clear(Theme.Accent);
        float cut = (float)Math.Min(1, t / 0.14);
        using (var black = new SolidBrush(Color.Black))
        {
            float x = r.Width * cut;
            g.FillPolygon(black, [new PointF(0, r.Height * 0.38f), new PointF(x, r.Height * 0.12f), new PointF(x, r.Height * 0.78f), new PointF(0, r.Height * 0.98f)]);
        }
        if (t > 0.12)
        {
            float stamp = t < 0.22 ? (float)(1.4 - (t - 0.12) / 0.1 * 0.4) : 1;
            var state = g.Save();
            g.TranslateTransform(r.Width / 2f, r.Height / 2f); g.RotateTransform(-6); g.ScaleTransform(stamp, stamp);
            var size = g.MeasureString("CLIP ", big); var size2 = g.MeasureString("SAVED", big);
            float total = size.Width + size2.Width, y = -size.Height / 2;
            using (var white = new SolidBrush(Color.White)) g.DrawString("CLIP ", big, white, -total / 2, y);
            using (var red = new SolidBrush(Theme.Accent)) g.DrawString("SAVED", big, red, -total / 2 + size.Width, y);
            g.Restore(state);
        }
        using (var white = new SolidBrush(Color.White)) g.DrawString(sub, small, white, new PointF(Theme.S(18), r.Height - Theme.S(26)));
    }

    /// <summary>Adaptive: a wash of the game's colour sweeps across, with a clean confirmation.</summary>
    void DrawAdaptive(Graphics g, Rectangle r, double t)
    {
        g.Clear(Theme.Bg);
        float sweep = (float)(t * 1.6 * r.Width) - r.Width * 0.3f;
        using (var wash = new LinearGradientBrush(new RectangleF(sweep - r.Width * 0.5f, 0, r.Width, r.Height), Color.Transparent, Theme.Alpha(Theme.Accent, 150), 0f) { WrapMode = WrapMode.TileFlipX })
            g.FillRectangle(wash, sweep - r.Width * 0.5f, 0, r.Width * 0.5f, r.Height);
        using (var text = new SolidBrush(Theme.Text)) g.DrawString("Clip saved", big, text, new RectangleF(0, Theme.S(10), r.Width, r.Height * 0.6f), Center);
        using (var acc = new SolidBrush(Theme.Accent)) g.DrawString(sub, small, acc, new RectangleF(0, r.Height * 0.64f, r.Width, r.Height * 0.2f), Center);
        Theme.Stroke(g, new RectangleF(0, 0, r.Width, r.Height), Theme.S(18), Theme.Alpha(Theme.Accent, 180), Theme.S(2f));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { tick.Dispose(); big.Dispose(); small.Dispose(); }
        base.Dispose(disposing);
    }
}
