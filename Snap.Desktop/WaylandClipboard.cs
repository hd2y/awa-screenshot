using System.Diagnostics;
using AwAUI.Graphics;
using AwAUI.Imaging;

// AwAUI 0.3.8's native Wayland clipboard currently offers text only.
internal static class WaylandClipboard
{
    public static async Task<Bitmap?> Read()
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            return null;
        try
        {
            using var process = Process.Start(new ProcessStartInfo("wl-paste", "--no-newline --type image/png")
            {
                UseShellExecute = false, RedirectStandardOutput = true
            })!;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var data = new MemoryStream();
            try
            {
                var buffer = new byte[81920];
                int count;
                while ((count = await process.StandardOutput.BaseStream.ReadAsync(buffer, timeout.Token)) > 0)
                {
                    if (data.Length + count > 64 * 1024 * 1024) throw new IOException("剪贴板 PNG 超过 64 MB");
                    data.Write(buffer, 0, count);
                }
                await process.WaitForExitAsync(timeout.Token);
                return process.ExitCode == 0 && data.Length > 0 ? PngCodec.Decode(data.ToArray()) : null;
            }
            finally { if (!process.HasExited) process.Kill(); }
        }
        catch (System.ComponentModel.Win32Exception) { return null; }
    }

    public static async Task<bool> Copy(Bitmap image)
    {
        if (!OperatingSystem.IsLinux() || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            return false;
        try
        {
            using var process = Process.Start(new ProcessStartInfo("wl-copy", "--type image/png")
            {
                UseShellExecute = false,
                RedirectStandardInput = true
            })!;
            await using (var input = process.StandardInput.BaseStream)
                await input.WriteAsync(PngCodec.Encode(image));
            await process.WaitForExitAsync();
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }
}
