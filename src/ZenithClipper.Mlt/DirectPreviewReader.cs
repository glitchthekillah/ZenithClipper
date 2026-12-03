using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using ZenithClipper.Editing;

namespace ZenithClipper.Mlt;

// Windows anonymous stdout pipes are small. A buffered named pipe lets FFmpeg pass
// full-resolution frames in large writes without paying for thousands of round trips.
internal sealed class DirectPreviewReader : IDisposable
{
    readonly Stream pipe;
    readonly Process decoder;
    readonly int frameBytes;
    readonly CancellationTokenRegistration cancellation;

    DirectPreviewReader(Stream pipe, Process decoder, int frameBytes, CancellationToken token)
    {
        this.pipe = pipe;
        this.decoder = decoder;
        this.frameBytes = frameBytes;
        cancellation = token.Register(Stop);
    }

    internal static DirectPreviewReader? Open(string? ffmpeg, SmartRender.Plan? plan, long start, FrameRate rate, int width, int height, CancellationToken token)
    {
        if (ffmpeg is null || plan is null || rate.Value > 30) return null;
        string name = "zenith-preview-" + Guid.NewGuid().ToString("N");
        using var connect = CancellationTokenSource.CreateLinkedTokenSource(token);
        var pipe = OperatingSystem.IsWindows() ? new NamedPipeServerStream(name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, 4 * 1024 * 1024, 0) : null;
        Process? process = null;
        try
        {
            var info = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = pipe is null };
            string seek = (plan.StartSeconds + rate.Seconds(start)).ToString("R", CultureInfo.InvariantCulture);
            foreach (var arg in new[] { "-v","error","-nostdin","-y","-ss",seek,"-i",plan.Media.Path,"-map","0:v:0","-an",
                "-vf",$"fps={rate.Numerator}/{rate.Denominator},scale={width}:{height},format=rgba","-f","rawvideo",pipe is null ? "pipe:1" : @"\\.\pipe\" + name })
                info.ArgumentList.Add(arg);
            process = Process.Start(info) ?? throw new IOException("Preview decoder did not start.");
            process.BeginErrorReadLine();
            if (pipe is null)
                return new(process.StandardOutput.BaseStream, process, checked(width * height * 4), token);
            connect.CancelAfter(TimeSpan.FromSeconds(3));
            pipe.WaitForConnectionAsync(connect.Token).GetAwaiter().GetResult();
            return new(pipe,process,checked(width * height * 4),token);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or System.ComponentModel.Win32Exception)
        {
            pipe?.Dispose();
            if (process != null) { try { if (!process.HasExited) process.Kill(); } finally { process.Dispose(); } }
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    internal byte[]? ReadFrame(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var pixels = GC.AllocateUninitializedArray<byte>(frameBytes);
        try { pipe.ReadExactly(pixels); return pixels; }
        catch (IOException) { token.ThrowIfCancellationRequested(); return null; }
    }

    void Stop() { try { if (!decoder.HasExited) decoder.Kill(); } catch (InvalidOperationException) { } }
    public void Dispose() { cancellation.Dispose(); Stop(); pipe.Dispose(); decoder.Dispose(); }
}
