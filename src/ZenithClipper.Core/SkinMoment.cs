using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZenithClipper;

/// <summary>A Supporter Pack skin's moment when a clip saves: its own save sound (synthesised, no asset files) and,
/// on Windows, its full save animation drawn by the panel app in a short-lived click-through window. Called by the
/// engine, so it fires for hotkey clips in-game too. Falls back to the normal clip sound with no skin.</summary>
public static partial class SkinMoment
{
    public static void ClipSaved(Settings settings, double seconds, string? linuxDevice = null)
    {
        var look = Appearance.Load();
        if (look.SkinSpec is not { } skin || !OperatingSystem.IsWindows()) { ClipSaveSound.Play(settings, linuxDevice); return; }
        if (settings.ClipSaveSound) PlayWav(Sound(skin.Name, "save"));
        if (!look.ReduceMotion) Show("save", seconds);
    }

    /// <summary>Plays the current skin's save moment without saving anything (Settings > Appearance preview).</summary>
    public static void Preview()
    {
        if (Appearance.Load().SkinSpec is not { } skin || !OperatingSystem.IsWindows()) return;
        PlayWav(Sound(skin.Name, "save")); Show("save", 30);
    }

    /// <summary>Recording (re)started: the skin's start sound. Ember stays silent, as before.</summary>
    public static void RecordingStarted(Settings settings)
    {
        if (Appearance.Load().SkinSpec is not { } skin || !OperatingSystem.IsWindows() || !settings.ClipSaveSound) return;
        PlayWav(Sound(skin.Name, "start"));
    }

    static void Show(string moment, double seconds)
    {
        try
        {
            string ui = Path.Combine(AppContext.BaseDirectory, "ZenithClipper.Windows.exe");
            if (!File.Exists(ui)) return;
            var info = new ProcessStartInfo(ui) { UseShellExecute = false, CreateNoWindow = true };
            info.ArgumentList.Add("--skin-moment"); info.ArgumentList.Add(moment);
            info.ArgumentList.Add(seconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            using var _ = Process.Start(info);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException) { }
    }

    /// <summary>Writes (once) and returns the WAV for a skin sound under the app data folder.</summary>
    public static string Sound(string skin, string kind)
    {
        string dir = Path.Combine(AppPaths.Root, "skin-sounds"), path = Path.Combine(dir, $"{skin.ToLowerInvariant()}-{kind}-v1.wav");
        try
        {
            if (File.Exists(path)) return path;
            Directory.CreateDirectory(dir);
            var samples = (skin, kind) switch
            {
                ("Netrunner", "save") => NetrunnerSave(),
                ("Netrunner", "start") => NetrunnerStart(),
                ("Acid", "save") => AcidSave(),
                ("Acid", "start") => AcidStart(),
                ("Fighter", "save") => FighterSave(),
                ("Fighter", "start") => FighterStart(),
                ("Rebel Menu", "save") => RebelSave(),
                ("Rebel Menu", "start") => RebelStart(),
                ("Adaptive", "save") => AdaptiveSave(),
                ("Adaptive", "start") => AdaptiveStart(),
                _ => [],
            };
            if (samples.Length == 0) return "";
            string temp = path + ".tmp"; File.WriteAllBytes(temp, Wav(samples)); File.Move(temp, path, true);
        }
        catch (IOException) { return ""; }
        catch (UnauthorizedAccessException) { return ""; }
        return path;
    }

    const int Rate = 44100;

    /// <summary>Digital crackle: bit-crushed noise bursts over a falling square chirp, then a clean high "lock" blip.</summary>
    static float[] NetrunnerSave()
    {
        var rnd = new Random(7); int n = (int)(Rate * 0.55); var s = new float[n]; double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Rate, v = 0;
            if (t < 0.32)
            {
                bool gate = ((int)(t * 70) % 3) != 1;
                double noise = Math.Round((rnd.NextDouble() * 2 - 1) * 4) / 4;
                double f = 1600 * Math.Pow(0.12, t / 0.32); phase += f / Rate;
                double sq = (phase % 1) < 0.5 ? 1 : -1;
                v = (gate ? noise * 0.45 : 0) + sq * 0.28 * (1 - t / 0.32);
            }
            else if (t < 0.5)
            {
                double u = t - 0.36; if (u > 0) v = Math.Sin(2 * Math.PI * 2093 * u) * 0.35 * Math.Exp(-u * 18) + Math.Sin(2 * Math.PI * 3136 * u) * 0.2 * Math.Exp(-u * 22);
            }
            s[i] = (float)(Math.Round(v * 16) / 16);
        }
        return Fade(s, 0.004, 0.03);
    }

    /// <summary>A low data hum rising into two quick blips.</summary>
    static float[] NetrunnerStart()
    {
        int n = (int)(Rate * 0.6); var s = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Rate;
            double hum = (Math.Sin(2 * Math.PI * 82 * t) + 0.5 * Math.Sin(2 * Math.PI * 164 * t * (1 + t))) * 0.3 * Math.Min(1, t / 0.15) * (1 - t / 0.6);
            double blip = 0;
            foreach (var (at, f) in new[] { (0.30, 1318.5), (0.42, 1760.0) }) { double u = t - at; if (u > 0) blip += Math.Sign(Math.Sin(2 * Math.PI * f * u)) * 0.18 * Math.Exp(-u * 30); }
            s[i] = (float)(hum + blip);
        }
        return Fade(s, 0.005, 0.05);
    }

    static float[] Render(double seconds, Func<double, double> f)
    {
        var s = new float[(int)(Rate * seconds)];
        for (int i = 0; i < s.Length; i++) s[i] = (float)Math.Clamp(f((double)i / Rate), -1, 1);
        return Fade(s, 0.003, 0.03);
    }
    static double Env(double t, double at, double decay) => t < at ? 0 : Math.Exp(-(t - at) * decay);
    static double Sq(double phase) => (phase % 1) < 0.5 ? 1 : -1;

    /// <summary>Acid: a sharp mechanical shutter (two clicks of filtered noise) and a short detuned synth stab.</summary>
    static float[] AcidSave()
    {
        var rnd = new Random(11); double lp = 0;
        return Render(0.42, t =>
        {
            double n = rnd.NextDouble() * 2 - 1; lp += (n - lp) * 0.55;
            double clicks = lp * (Env(t, 0, 90) + Env(t, 0.06, 110)) * 0.9;
            double stab = (Sq(t * 523.25) + Sq(t * 528) + Sq(t * 784)) / 3 * Env(t, 0.1, 9) * 0.35;
            return clicks + stab;
        });
    }
    static float[] AcidStart() => Render(0.35, t => (Sq(t * 261.6) + Sq(t * 392 * (1 + t * 0.2))) / 2 * Env(t, 0, 8) * 0.3);

    /// <summary>Fighter: a heavy impact (pitch-dropping sine thump plus noise crack) with a short ring-out.</summary>
    static float[] FighterSave()
    {
        var rnd = new Random(5); double ph = 0;
        return Render(0.6, t =>
        {
            double f = 140 * Math.Exp(-t * 9) + 45; ph += f / Rate;
            double thump = Math.Sin(2 * Math.PI * ph) * Env(t, 0, 6) * 0.9;
            double crack = (rnd.NextDouble() * 2 - 1) * Env(t, 0, 40) * 0.6;
            double ring = Math.Sin(2 * Math.PI * 880 * t) * Env(t, 0.02, 14) * 0.12;
            return thump + crack + ring;
        });
    }
    static float[] FighterStart() => Render(0.5, t => (Math.Sin(2 * Math.PI * 220 * t) * Env(t, 0, 7) + Math.Sin(2 * Math.PI * 330 * t) * Env(t, 0.12, 7) + Math.Sin(2 * Math.PI * 440 * t) * Env(t, 0.24, 6)) * 0.3);

    /// <summary>Rebel Menu: a blade swipe (rising filtered noise sweep) with a bright metallic tick at the end.</summary>
    static float[] RebelSave()
    {
        var rnd = new Random(17); double lp = 0;
        return Render(0.38, t =>
        {
            double cutoff = Math.Min(0.95, 0.05 + t * 3.2); double n = rnd.NextDouble() * 2 - 1; lp += (n - lp) * cutoff;
            double swipe = (n - lp) * Math.Sin(Math.Min(1, t / 0.22) * Math.PI) * 0.7;
            double tick = (Math.Sin(2 * Math.PI * 3520 * t) + 0.5 * Math.Sin(2 * Math.PI * 5274 * t)) * Env(t, 0.22, 35) * 0.3;
            return swipe + tick;
        });
    }
    static float[] RebelStart() => Render(0.22, t => (Sq(t * 1046.5) * Env(t, 0, 30) + Sq(t * 1568) * Env(t, 0.07, 30)) * 0.22);

    /// <summary>Adaptive: a soft, neutral two-note chime that suits any game.</summary>
    static float[] AdaptiveSave() => Render(0.55, t => (Math.Sin(2 * Math.PI * 659.3 * t) * Env(t, 0, 7) + Math.Sin(2 * Math.PI * 987.8 * t) * Env(t, 0.09, 6)) * 0.35);
    static float[] AdaptiveStart() => Render(0.4, t => Math.Sin(2 * Math.PI * (330 + 220 * t) * t) * Math.Sin(Math.PI * Math.Min(1, t / 0.4)) * 0.3);

    static float[] Fade(float[] s, double inSeconds, double outSeconds)
    {
        int a = (int)(Rate * inSeconds), b = (int)(Rate * outSeconds);
        for (int i = 0; i < a && i < s.Length; i++) s[i] *= i / (float)a;
        for (int i = 0; i < b && i < s.Length; i++) s[s.Length - 1 - i] *= i / (float)b;
        return s;
    }

    static byte[] Wav(float[] samples)
    {
        using var ms = new MemoryStream(); using var w = new BinaryWriter(ms);
        int bytes = samples.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + bytes); w.Write("WAVEfmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16); w.Write("data"u8); w.Write(bytes);
        foreach (var v in samples) w.Write((short)Math.Clamp(v * 32000, short.MinValue, short.MaxValue));
        w.Flush(); return ms.ToArray();
    }

    static void PlayWav(string path)
    {
        if (path.Length == 0 || !File.Exists(path)) return;
        try { PlaySound(path, IntPtr.Zero, 0x00020003); } catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string sound, IntPtr module, uint flags);
}
