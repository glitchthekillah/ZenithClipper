using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace ZenithClipper.Windows.Ui;

/// <summary>"What to record": a live preview of every screen and every open app, with the app's real name and icon,
/// so people can find the game they mean even when its process is called something like "Game-Win64-Shipping".</summary>
sealed class CapturePicker : Form
{
    public sealed record Choice(bool IsScreen, int Monitor, string App);
    sealed record Card(Choice Choice, string Name, string Detail, Bitmap? Shot, Icon? Icon);

    readonly List<Card> cards = [];
    readonly Action<Choice> pick;
    readonly Choice current;
    readonly int cols, cardW, cardH, thumbH, pad = Theme.S(18), gap = Theme.S(12), headH = Theme.S(34);
    readonly int screensCount;
    int hover = -1, scroll, contentH;
    bool done;

    CapturePicker(Form owner, Choice current, Action<Choice> pick)
    {
        this.current = current; this.pick = pick;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; KeyPreview = true;
        BackColor = Theme.Raised; Font = Theme.Body; DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        // Screens, in the same order the recorder counts them (main screen first)
        var screens = Screen.AllScreens.OrderByDescending(s => s.Primary).ToArray();
        screensCount = screens.Length;
        for (int i = 0; i < screens.Length; i++)
        {
            var s = screens[i];
            string name = screens.Length == 1 ? "Whole screen" : $"Screen {i + 1}{(s.Primary ? " (main)" : "")}";
            cards.Add(new Card(new Choice(true, i, ""), name, $"{s.Bounds.Width}×{s.Bounds.Height}", ShootScreen(s.Bounds), null));
        }
        foreach (var a in CaptureWindows.List().Take(24))
        {
            string? exe = ExePath(a.Window);
            string name = FriendlyName(exe, a.App);
            Icon? icon = null; try { if (exe != null) icon = Icon.ExtractAssociatedIcon(exe); } catch { }
            cards.Add(new Card(new Choice(false, 0, a.App), name, a.Title, a.Width > 0 ? ShootWindow(a.Window) : null, icon));
        }

        var area = Screen.FromControl(owner).WorkingArea;
        cols = area.Width >= Theme.S(1100) ? 3 : 2;
        cardW = Theme.S(250); thumbH = cardW * 9 / 16; cardH = thumbH + Theme.S(58);
        int w = pad * 2 + cols * cardW + (cols - 1) * gap;
        int appsRows = (int)Math.Ceiling((cards.Count - screensCount) / (double)cols), screenRows = (int)Math.Ceiling(screensCount / (double)cols);
        contentH = Theme.S(56) + headH + screenRows * (cardH + gap) + (cards.Count > screensCount ? headH + appsRows * (cardH + gap) : 0) + pad;
        int h = Math.Min(contentH, area.Height - Theme.S(80));
        Bounds = new Rectangle(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
        hover = cards.FindIndex(c => c.Choice == current);
    }

    public static void Show(Form owner, Choice current, Action<Choice> pick)
    {
        var p = new CapturePicker(owner, current, pick);
        p.FormClosed += (_, _) => p.BeginInvoke(() => { foreach (var c in p.cards) { c.Shot?.Dispose(); c.Icon?.Dispose(); } p.Dispose(); });
        p.Show(owner);
        Native.StyleWindow(p);
        p.Activate();
    }

    /// <summary>For the screenshot test mode: the picker drawn to an image, never shown on screen.</summary>
    internal static Bitmap Snapshot(Form owner)
    {
        using var p = new CapturePicker(owner, new(true, 0, ""), _ => { }) { done = true };
        var bmp = new Bitmap(p.Width, p.Height);
        p.DrawToBitmap(bmp, new Rectangle(Point.Empty, p.Size));
        foreach (var c in p.cards) { c.Shot?.Dispose(); c.Icon?.Dispose(); }
        return bmp;
    }

    protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.ExStyle |= 0x80; return cp; } }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Finish(null); }
    void Finish(Choice? c) { if (done) return; done = true; Close(); if (c != null) pick(c); }

    // ---- Layout ----
    Rectangle CardRect(int i)
    {
        bool screen = i < screensCount; int k = screen ? i : i - screensCount;
        int screenRows = (int)Math.Ceiling(screensCount / (double)cols);
        int y0 = Theme.S(56) + headH + (screen ? 0 : screenRows * (cardH + gap) + headH);
        return new Rectangle(pad + k % cols * (cardW + gap), y0 + k / cols * (cardH + gap) - scroll, cardW, cardH);
    }
    int At(Point p) { for (int i = 0; i < cards.Count; i++) if (CardRect(i).Contains(p)) return i; return -1; }

    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = At(e.Location); if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
    protected override void OnMouseClick(MouseEventArgs e) { base.OnMouseClick(e); int i = At(e.Location); if (i >= 0) Finish(cards[i].Choice); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        int next = Math.Clamp(scroll - Math.Sign(e.Delta) * Theme.S(60), 0, Math.Max(0, contentH - Height));
        if (next != scroll) { scroll = next; Invalidate(); }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape) { Finish(null); return; }
        if (e.KeyCode == Keys.Enter && hover >= 0) { Finish(cards[hover].Choice); return; }
        int step = e.KeyCode switch { Keys.Right => 1, Keys.Left => -1, Keys.Down => cols, Keys.Up => -cols, _ => 0 };
        if (step == 0) return;
        hover = Math.Clamp((hover < 0 ? 0 : hover) + step, 0, cards.Count - 1);
        var r = CardRect(hover);
        if (r.Bottom > Height) scroll += r.Bottom - Height + pad; else if (r.Top < Theme.S(56)) scroll = Math.Max(0, scroll - (Theme.S(56) - r.Top));
        Invalidate(); e.Handled = true;
    }

    // ---- Drawing ----
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.Clear(Theme.Raised); Theme.Prep(g); g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        for (int i = 0; i < cards.Count; i++) { var r = CardRect(i); if (r.Bottom > Theme.S(50) && r.Top < Height) DrawCard(g, i, r); }
        // Title bar stays put while the cards scroll under it
        using (var b = new SolidBrush(Theme.Raised)) g.FillRectangle(b, 0, 0, Width, Theme.S(54));
        Theme.Label(g, "What should ZenithClipper record?", Theme.Strong, Theme.Text, new Rectangle(pad, 0, Width - pad * 2, Theme.S(54)));
        Theme.Label(g, "Sound comes from every app either way", Theme.Small, Theme.Muted, new Rectangle(pad, 0, Width - pad * 2, Theme.S(54)), TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        Head(g, screensCount == 1 ? "Screen" : "Screens", CardRect(0).Top - headH);
        if (cards.Count > screensCount) Head(g, "One app, even when it's behind other windows", CardRect(screensCount).Top - headH);
    }
    void Head(Graphics g, string text, int y) { if (y > Theme.S(40) && y < Height) Theme.Label(g, text, Theme.Small, Theme.Muted, new Rectangle(pad, y, Width - pad * 2, headH)); }

    void DrawCard(Graphics g, int i, Rectangle r)
    {
        var c = cards[i]; bool sel = c.Choice == current, hot = i == hover;
        Theme.Fill(g, r, Theme.S(12f), hot ? Theme.Hover : Theme.Bg);
        if (sel || hot) Theme.Stroke(g, RectangleF.Inflate(r, -0.5f, -0.5f), Theme.S(12f), sel ? Theme.Accent : Theme.Line, sel ? Theme.S(2f) : 1);
        var thumb = new Rectangle(r.X + Theme.S(8), r.Y + Theme.S(8), r.Width - Theme.S(16), thumbH - Theme.S(8));
        using (var path = Theme.Round(thumb, Theme.S(8f)))
        {
            var clip = g.Clip; g.SetClip(path);
            using (var bg = new SolidBrush(Color.FromArgb(10, 11, 13))) g.FillRectangle(bg, thumb);
            if (c.Shot != null) g.DrawImage(c.Shot, Fit(c.Shot.Size, thumb));
            else if (c.Icon != null) { int s = Theme.S(48); g.DrawIcon(c.Icon, new Rectangle(thumb.X + (thumb.Width - s) / 2, thumb.Y + (thumb.Height - s) / 2, s, s)); }
            g.Clip = clip;
        }
        if (sel) Theme.Label(g, "Recording", Theme.Small, Theme.Accent, new Rectangle(thumb.X + Theme.S(8), thumb.Y + Theme.S(4), thumb.Width - Theme.S(16), Theme.S(20)), TextFormatFlags.Top | TextFormatFlags.Right);
        int tx = r.X + Theme.S(12), ty = thumb.Bottom + Theme.S(8);
        if (c.Icon != null) { g.DrawIcon(c.Icon, new Rectangle(tx, ty + Theme.S(2), Theme.S(18), Theme.S(18))); tx += Theme.S(26); }
        Theme.Label(g, c.Name, Theme.Strong, Theme.Text, new Rectangle(tx, ty, r.Right - tx - Theme.S(10), Theme.S(22)), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        Theme.Label(g, c.Detail, Theme.Small, Theme.Muted, new Rectangle(r.X + Theme.S(12), ty + Theme.S(23), r.Width - Theme.S(22), Theme.S(20)), TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
    }
    static Rectangle Fit(Size s, Rectangle box)
    {
        double k = Math.Min(box.Width / (double)s.Width, box.Height / (double)s.Height);
        int w = (int)(s.Width * k), h = (int)(s.Height * k);
        return new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
    }

    // ---- Previews and names ----
    static Bitmap? ShootScreen(Rectangle b)
    {
        try
        {
            using var full = new Bitmap(b.Width, b.Height);
            using (var g = Graphics.FromImage(full)) g.CopyFromScreen(b.Location, Point.Empty, b.Size);
            return Shrink(full);
        }
        catch { return null; }
    }
    static Bitmap? ShootWindow(nint h)
    {
        try
        {
            if (!GetWindowRect(h, out var r)) return null;
            int w = r.Right - r.Left, ht = r.Bottom - r.Top; if (w < 50 || ht < 50) return null;
            using var full = new Bitmap(w, ht);
            using (var g = Graphics.FromImage(full)) { nint dc = g.GetHdc(); try { PrintWindow(h, dc, 2 /* PW_RENDERFULLCONTENT */); } finally { g.ReleaseHdc(dc); } }
            return Shrink(full);
        }
        catch { return null; }
    }
    static Bitmap Shrink(Bitmap full)
    {
        int w = Theme.S(480), h = Math.Max(1, full.Height * w / full.Width);
        var small = new Bitmap(w, h);
        using var g = Graphics.FromImage(small); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, w, h);
        return small;
    }
    static string? ExePath(nint window)
    {
        try { GetWindowThreadProcessId(window, out uint pid); using var p = Process.GetProcessById((int)pid); return p.MainModule?.FileName; } catch { return null; }
    }
    /// <summary>The name the app gives itself (file description or product name), not its process name.</summary>
    static string FriendlyName(string? exe, string fallback)
    {
        try
        {
            if (exe != null)
            {
                var v = FileVersionInfo.GetVersionInfo(exe);
                // Helper processes (Steam's web helper, launchers) go by their product's name
                bool helper = v.FileDescription?.Contains("Helper", StringComparison.OrdinalIgnoreCase) == true;
                foreach (var n in helper ? new[] { v.ProductName, v.FileDescription } : new[] { v.FileDescription, v.ProductName })
                    if (!string.IsNullOrWhiteSpace(n) && n.Length <= 48 && !n.Contains("Shipping", StringComparison.OrdinalIgnoreCase)) return n.Trim();
            }
        }
        catch { }
        return fallback.Replace("-Win64-Shipping", "", StringComparison.OrdinalIgnoreCase).Replace("-Shipping", "", StringComparison.OrdinalIgnoreCase);
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
}
