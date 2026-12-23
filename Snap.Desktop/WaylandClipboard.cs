using System.Diagnostics;
using AwAUI.Graphics;
using AwAUI.Imaging;

// AwAUI 0.3.8's native Wayland clipboard currently offers text only.
internal static class WaylandClipboard
{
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
