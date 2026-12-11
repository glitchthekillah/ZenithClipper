namespace ZenithClipper;

/// <summary>Whether this PC has the Supporter Pack. The panel sets it after the Zenith account says the pack is owned,
/// so the editor and engine (which never sign in) can read it from a file. Skins only apply while it is on.</summary>
public static class Supporter
{
    static string FilePath => Path.Combine(AppPaths.Root, "supporter.txt");
    const string Mark = "clipper-supporter";
    public static bool Unlocked
    {
        get { try { return File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() == Mark; } catch (IOException) { return false; } }
    }
    public static void Set(bool owned)
    {
        try
        {
            if (owned) { Directory.CreateDirectory(AppPaths.Root); File.WriteAllText(FilePath, Mark); }
            else if (File.Exists(FilePath)) File.Delete(FilePath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
