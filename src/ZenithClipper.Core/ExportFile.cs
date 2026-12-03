namespace ZenithClipper;

internal static class ExportFile
{
    internal static async Task PublishAsync(string temp, string output, CancellationToken ct)
    {
        for (int attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try { File.Move(temp, output, false); return; }
            catch (IOException ex) when (OperatingSystem.IsWindows() && (ex.HResult & 0xffff) is (32 or 33) && attempt < 5)
            {
                await Task.Delay(100 << attempt, ct);
            }
        }
    }
}
