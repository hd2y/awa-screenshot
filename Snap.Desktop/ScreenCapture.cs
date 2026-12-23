using System.Diagnostics;
using System.Runtime.InteropServices;
using AwAUI.Graphics;
using AwAUI.Imaging;

// Desktop capture isn't part of AwAUI's clipboard or window APIs.
internal static partial class ScreenCapture
{
    public static Bitmap Grab()
    {
        if (OperatingSystem.IsWindows()) return GrabWindows();
        var directory = Directory.CreateTempSubdirectory("snap-");
        try
        {
            var path = Path.Combine(directory.FullName, "screen.png");
            if (OperatingSystem.IsMacOS())
            {
                if (Run("/usr/sbin/screencapture", "-x", "-m", "-t", "png", path))
                    return PngCodec.Load(path);
                throw new InvalidOperationException("请在系统设置中允许屏幕录制，然后重试");
            }

            bool wayland = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY"));
            if ((wayland && Run("grim", path)) || Run("gnome-screenshot", "-f", path) ||
                Run("spectacle", "-b", "-n", "-f", "-o", path) ||
                (!wayland && Run("import", "-window", "root", "png32:" + path)))
                return PngCodec.Load(path);
            throw new InvalidOperationException(wayland
                ? "请允许抓屏并安装 grim、gnome-screenshot 或 spectacle"
                : "请安装 ImageMagick 或 gnome-screenshot");
        }
        finally { directory.Delete(true); }
    }

    static bool Run(string tool, params string[] args)
    {
        var info = new ProcessStartInfo(tool) { UseShellExecute = false };
        foreach (var arg in args) info.ArgumentList.Add(arg);
        try
        {
            using var process = Process.Start(info)!;
            if (!process.WaitForExit(30000)) { process.Kill(); return false; }
            return process.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    static unsafe Bitmap GrabWindows()
    {
        int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
        nint screen = GetDC(0), memory = CreateCompatibleDC(screen);
        // Top-down, 32-bit BI_RGB. GDI doesn't guarantee the alpha byte.
        int* header = stackalloc int[11] { 40, w, -h, (32 << 16) | 1, 0, 0, 0, 0, 0, 0, 0 };
        nint dib = CreateDIBSection(screen, header, 0, out var bits, 0, 0);
        nint previous = SelectObject(memory, dib);
        try
        {
            if (screen == 0 || previous == 0 || bits == 0 ||
                BitBlt(memory, 0, 0, w, h, screen, 0, 0, 0x40CC0020) == 0)
                throw new InvalidOperationException("无法读取桌面，请确认屏幕未锁定");
            GdiFlush();
            var image = new Bitmap(new(w, h));
            for (int y = 0; y < h; y++)
            {
                var row = image.GetRow(y);
                var src = (byte*)bits + y * w * 4;
                for (int x = 0; x < w * 4; x += 4)
                {
                    row[x] = src[x + 2]; row[x + 1] = src[x + 1];
                    row[x + 2] = src[x]; row[x + 3] = 255;
                }
            }
            return image;
        }
        finally
        {
            SelectObject(memory, previous);
            DeleteObject(dib);
            DeleteDC(memory);
            ReleaseDC(0, screen);
        }
    }

    [LibraryImport("user32")] private static partial int GetSystemMetrics(int index);
    [LibraryImport("user32")] private static partial nint GetDC(nint window);
    [LibraryImport("user32")] private static partial int ReleaseDC(nint window, nint dc);
    [LibraryImport("gdi32")] private static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32")] private static unsafe partial nint CreateDIBSection(nint dc, int* info, uint usage, out nint bits, nint section, uint offset);
    [LibraryImport("gdi32")] private static partial nint SelectObject(nint dc, nint obj);
    [LibraryImport("gdi32")] private static partial int BitBlt(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, uint rop);
    [LibraryImport("gdi32")] private static partial int GdiFlush();
    [LibraryImport("gdi32")] private static partial int DeleteObject(nint obj);
    [LibraryImport("gdi32")] private static partial int DeleteDC(nint dc);
}
