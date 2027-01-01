using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ZenithClipper;

/// <summary>
/// Anonymous crash and error reports. Problems are saved on this computer first; the panel asks whether to send them
/// (or sends without asking if the user chose Always, or never if they chose Never). A report carries the error, the
/// version, the last lines of engine.log and basic specs: no account, no name, no file paths.
/// </summary>
public static class CrashReports
{
    const string Url = "https://accounts.zenithapp.dev/v1/report";
    static string Dir => Path.Combine(AppPaths.Root, "reports");
    static string ChoiceFile => Path.Combine(Dir, "choice.txt");
    static int installed;

    /// <summary>ask, always or never</summary>
    public static string Choice
    {
        get { try { var c = File.ReadAllText(ChoiceFile).Trim(); return c is "always" or "never" ? c : "ask"; } catch { return "ask"; } }
        set { try { Directory.CreateDirectory(Dir); File.WriteAllText(ChoiceFile, value); } catch { } }
    }

    /// <summary>Catch anything this process doesn't handle itself. Call once at startup.</summary>
    public static void Install(string component)
    {
        if (Interlocked.Exchange(ref installed, 1) == 1) return;
        AppDomain.CurrentDomain.UnhandledException += (_, e) => { if (e.ExceptionObject is Exception ex) Record(ex, component, "crash"); };
        TaskScheduler.UnobservedTaskException += (_, e) => { Record(e.Exception.GetBaseException(), component, "error"); e.SetObserved(); };
    }

    /// <summary>Saves a report for the next time the panel opens (or sends it now if the user chose Always).</summary>
    public static void Record(Exception ex, string component, string kind = "error", string? message = null)
    {
        try
        {
            if (Choice == "never") return;
            var r = Build(ex, component, kind, message);
            Directory.CreateDirectory(Dir);
            var files = Directory.GetFiles(Dir, "*.json"); if (files.Length >= 10) return;
            // The same problem twice in a row is one report
            string key = Clean(r["message"]?.ToString() ?? "");
            if (files.Any(f => { try { return JsonNode.Parse(File.ReadAllText(f))?["message"]?.ToString() == key; } catch { return false; } })) return;
            var path = Path.Combine(Dir, $"{DateTime.UtcNow:yyyyMMddHHmmssfff}.json");
            File.WriteAllText(path, r.ToJsonString());
            if (Choice == "always") _ = SendAndDeleteAsync(path);
        }
        catch { }
    }

    public static string[] Pending() { try { return Directory.Exists(Dir) ? Directory.GetFiles(Dir, "*.json").OrderBy(f => f).ToArray() : []; } catch { return []; } }
    public static string Describe(string path) { try { return JsonNode.Parse(File.ReadAllText(path))!.ToJsonString(new JsonSerializerOptions { WriteIndented = true }); } catch { return ""; } }
    public static void Discard(string path) { try { File.Delete(path); } catch { } }
    public static async Task<bool> SendAndDeleteAsync(string path)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            var body = JsonNode.Parse(await File.ReadAllTextAsync(path));
            var res = await http.PostAsJsonAsync(Url, body);
            if (res.IsSuccessStatusCode || (int)res.StatusCode is 400 or 413) File.Delete(path);
            return res.IsSuccessStatusCode;
        }
        catch { return false; }
    }

    static JsonObject Build(Exception ex, string component, string kind, string? message)
    {
        string log = "";
        try { var l = Path.Combine(AppPaths.Root, "engine.log"); if (File.Exists(l)) { var lines = File.ReadAllLines(l); log = string.Join('\n', lines.Skip(Math.Max(0, lines.Length - 60))); } } catch { }
        return new JsonObject
        {
            ["app"] = "ZenithClipper", ["version"] = Updates.Current.ToString(3), ["kind"] = kind,
            ["message"] = Trim(Clean(message ?? $"{component}: {ex.GetType().Name}: {ex.Message}"), 1000),
            ["stack"] = Trim(Clean(ex.ToString()), 12000), ["log"] = Trim(Clean(log), 20000), ["extra"] = $"component: {component}", ["specs"] = Specs(),
        };
    }

    static string Trim(string s, int n) => s.Length <= n ? s : s[..n];
    // Paths, user names and email addresses can identify someone: strip them before anything is saved
    internal static string Clean(string s)
    {
        // A folder to the end of its line or quote, names of clips included. Lines of a stack keep theirs: those are this app's own source
        s = Regex.Replace(s, @"(?m)^(?!\s+at ).*$", m => Regex.Replace(m.Value, @"(?:\b[A-Za-z]:[\\/](?!/)|\\\\|/(?:home|Users|mnt|media|run|srv|data|var|tmp|Volumes)/)[^""'\n]*", "[path]"));
        foreach (var v in new[] { Environment.UserName, Environment.GetEnvironmentVariable("HOME"), Environment.GetEnvironmentVariable("USERPROFILE") })
            if (!string.IsNullOrEmpty(v) && v.Length > 2) s = s.Replace(v, "[user]", StringComparison.OrdinalIgnoreCase);
        s = Regex.Replace(s, @"[\w.+-]+@[\w-]+\.[\w.]+", "[email]");
        return s;
    }

    static JsonObject Specs()
    {
        string cpu = "", gpu = ""; long ram = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1048576;
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"); cpu = (k?.GetValue("ProcessorNameString") as string ?? "").Trim();
                using var g = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000"); gpu = g?.GetValue("DriverDesc") as string ?? "";
            }
            else if (OperatingSystem.IsLinux())
            {
                cpu = File.ReadLines("/proc/cpuinfo").FirstOrDefault(l => l.StartsWith("model name"))?.Split(':', 2)[1].Trim() ?? "";
                gpu = File.Exists("/proc/driver/nvidia/version") ? File.ReadLines("/proc/driver/nvidia/version").First() : "";
            }
        }
        catch { }
        string os = RuntimeInformation.OSDescription;
        if (OperatingSystem.IsLinux())
        {
            try { os = File.ReadLines("/etc/os-release").FirstOrDefault(l => l.StartsWith("PRETTY_NAME="))?[12..].Trim('"') + $" ({RuntimeInformation.OSDescription})"; } catch { }
            os += $", {Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")} {Environment.GetEnvironmentVariable("XDG_SESSION_TYPE")}{(Environment.GetEnvironmentVariable("APPIMAGE") != null ? ", AppImage" : "")}";
        }
        return new JsonObject { ["os"] = os, ["arch"] = RuntimeInformation.OSArchitecture.ToString(), ["cpu"] = cpu, ["cores"] = Environment.ProcessorCount, ["ramMB"] = ram, ["gpu"] = gpu.Trim() };
    }
}
