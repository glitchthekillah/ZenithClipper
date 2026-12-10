using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ZenithClipper.Windows.Ui;

/// <summary>A skin's full-screen-moment when a clip saves: a short, click-through, never-focused band near the top
/// of the screen that plays the skin's save animation and closes itself. Launched by the engine with
/// --skin-moment save &lt;seconds&gt;, so it shows for hotkey clips in-game too.</summary>
sealed class SaveMoment : Form
{
    const int DurationMs = 1100;
    readonly System.Windows.Forms.Timer tick = new() { Interval = 15 };
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly Random rnd = new();
    readonly string sub;
    readonly Font big, small;

    public SaveMoment(double seconds)
    {
        sub = $"WRITE OK  //  {Theme.Duration(seconds)}  //  {DateTime.Now:HH:mm:ss}";
        big = new Font(Theme.Display.FontFamily, 40f, FontStyle.Bold);
        small = new Font(Theme.Mono.FontFamily, 11f);
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true;
        BackColor = Color.Black; DoubleBuffered = true;
        var screen = Screen.FromPoint(Cursor.Position).Bounds;
        Size = new Size(Theme.S(760), Theme.S(180));
        Location = new Point(screen.X + (screen.Width - Width) / 2, screen.Y + (int)(screen.Height * 0.14));
        using (var path = Theme.Round(new RectangleF(0, 0, Width, Height), Theme.S(18))) Region = new Region(path);
        tick.Tick += (_, _) =>
        {
            double t = clock.ElapsedMilliseconds / (double)DurationMs;
            if (t >= 1) { tick.Stop(); Close(); return; }
            Opacity = t < 0.08 ? t / 0.08 : t > 0.78 ? Math.Max(0, (1 - t) / 0.22) : 1;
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

    void Draw(Graphics g, Rectangle r, double t)
    {
        Theme.Prep(g); g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(4, 4, 8));
        // Scanlines over everything, like a CRT feed.
        using (var scan = new Pen(Color.FromArgb(18, 255, 255, 255))) for (int y = 0; y < r.Height; y += 3) g.DrawLine(scan, 0, y, r.Width, y);

        bool tearing = t < 0.3;
        float split = tearing ? Theme.S(14f) : (float)Math.Max(Theme.S(2f), Theme.S(10f) * (1 - (t - 0.3) / 0.35));
        if (tearing)
        {
            // Torn horizontal slices in the glitch channels.
            for (int i = 0; i < 6; i++)
            {
                int h = rnd.Next(Theme.S(6), Theme.S(28)), y = rnd.Next(0, r.Height - h), x = rnd.Next(-Theme.S(40), Theme.S(40));
                using var b = new SolidBrush(Color.FromArgb(70, i % 2 == 0 ? Theme.Alt : Theme.Alt2));
                g.FillRectangle(b, x, y, r.Width, h);
            }
        }
        var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        var textBox = new RectangleF(0, Theme.S(18), r.Width, r.Height * 0.62f);
        float jitter = tearing ? rnd.Next(-Theme.S(10), Theme.S(10)) : 0;
        using (var red = new SolidBrush(Color.FromArgb(220, Theme.Alt2))) g.DrawString("CLIP SAVED", big, red, Offset(textBox, -split + jitter, 0), center);
        using (var cyan = new SolidBrush(Color.FromArgb(220, Theme.Alt))) g.DrawString("CLIP SAVED", big, cyan, Offset(textBox, split + jitter, 0), center);
        using (var white = new SolidBrush(Theme.Text)) g.DrawString("CLIP SAVED", big, white, Offset(textBox, jitter, 0), center);
        if (tearing)
        {
            // Displace a band of the finished frame sideways: the screen-tear.
            int y = rnd.Next(Theme.S(30), Theme.S(110)), h = Theme.S(16);
            using var b = new SolidBrush(Color.FromArgb(150, Theme.Bg));
            g.FillRectangle(b, rnd.Next(-Theme.S(30), Theme.S(30)), y, r.Width, h);
        }
        using (var acc = new SolidBrush(Theme.Accent)) g.DrawString(sub, small, acc, new RectangleF(0, r.Height * 0.66f, r.Width, r.Height * 0.2f), center);
        // Progress rule along the bottom and the chamfered outline.
        using (var rule = new SolidBrush(Theme.Alt)) g.FillRectangle(rule, 0, r.Height - Theme.S(4), (float)(r.Width * Math.Min(1, t / 0.6)), Theme.S(4));
        Theme.Stroke(g, new RectangleF(0, 0, r.Width, r.Height), Theme.S(18), Theme.Alt2, Theme.S(2f));
    }
    static RectangleF Offset(RectangleF r, float dx, float dy) { r.Offset(dx, dy); return r; }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { tick.Dispose(); big.Dispose(); small.Dispose(); }
        base.Dispose(disposing);
    }
}
