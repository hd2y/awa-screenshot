using System.Runtime.InteropServices;
using AwAUI;
using AwAUI.Graphics;

namespace Snap;

public static class Scrolling
{
    // Compare samples across the interior to ignore scrollbars and minor edge changes.
    public static int Offset(Bitmap previous, Bitmap next)
    {
        int h = previous.Height, w = previous.Width;
        if (h != next.Height || w != next.Width || w < 32 || h < 80) return -1;
        int best = -1;
        for (int shift = 0; shift <= h * 3 / 4; shift++)
        {
            int rows = 0, bad = 0, detail = 0;
            for (int y = 2; y < h - shift - 2; y += Math.Max(1, (h - shift) / 120))
            {
                var a = previous.GetRow(y + shift);
                var b = next.GetRow(y);
                int mismatches = 0;
                bool varied = false;
                for (int x = w / 32; x < w - w / 32; x += Math.Max(1, w / 96))
                {
                    int i = 4 * x;
                    if (a[i] != b[i] || a[i+1] != b[i+1] || a[i+2] != b[i+2])
                        mismatches++;
                    if (Math.Abs(a[i] - a[0]) + Math.Abs(a[i+1] - a[1]) + Math.Abs(a[i+2] - a[2]) > 40 ||
                        Math.Abs(a[i] - previous.GetRow(0)[i]) > 24) varied = true;
                }
                rows++;
                if (mismatches > 1) bad++;
                else if (varied) detail++;
                if (bad > 5) break;
            }
            if (bad * 25 > rows || bad > 5) continue;
            if (shift == 0) return 0;
            if (detail < 4) continue;
            if (best >= 0) return -1; // repeated pattern, no unique alignment
            best = shift;
        }
        return best;
    }

    public static Bitmap Append(Bitmap whole, Bitmap next, int rows)
    {
        if (whole.Width != next.Width || rows <= 0 || rows > next.Height) throw new ArgumentException();
        var result = new Bitmap(new(whole.Width, whole.Height + rows), whole.Format);
        for (int i = 0; i < whole.Height; i++) whole.GetRow(i).CopyTo(result.GetRow(i));
        for (int i = 0; i < rows; i++) next.GetRow(next.Height - rows + i).CopyTo(result.GetRow(whole.Height + i));
        return result;
    }
}

public sealed partial class Editor
{
    Bitmap? longImage;
    protected override void OnUnmount() { Doc.Dispose(); longImage?.Dispose(); }

    async void Scroll()
    {
        if (HostWindow is not { } host || busy) return;
        var region = Doc.Selection;
        if (!OperatingSystem.IsWindows() || longImage != null || Doc.HasMarks || region.Width < 64 || region.Height < 180)
        {
            warning = "Windows 下请先框选至少 64 × 180 的滚动区域，再添加标注";
            Refresh();
            return;
        }
        var ui = new UIThread(host.Host!.Dispatcher!);
        busy = true;
        warning = "自动向下滚动 · 移动鼠标停止 · 请避开固定标题栏";
        Refresh();
        try
        {
            await Task.Delay(900);
            await ui;
            if (host.IsClosed) return;
            host.Hide();
            await Task.Delay(280);
            var (result, message) = await Task.Run(() => Collect(region));
            await ui;
            if (host.IsClosed) { result?.Dispose(); return; }
            warning = message;
            if (result != null)
            {
                longImage = result;
                Doc.Dispose();
                Doc = new Document(result);
                Doc.SelectAll();
            }
        }
        catch (Exception ex) { await ui; warning = "滚动失败 · " + ex.Message; }
        finally
        {
            await ui;
            busy = false;
            if (!host.IsClosed) { host.BringToFront(); canvas.Current?.Focus(); Refresh(); }
        }
    }

    async Task<(Bitmap?, string)> Collect(Rect region)
    {
        int x = (int)region.Center.X, y = (int)region.Center.Y;
        Bitmap Frame()
        {
            using var screen = Capture();
            if (region.Right > screen.Width || region.Bottom > screen.Height) throw new IOException("显示区域变化");
            var frame = new Bitmap(new((int)region.Width, (int)region.Height), screen.Format);
            for (int i = 0; i < frame.Height; i++)
                screen.GetRow((int)region.Y + i).Slice((int)region.X * 4, frame.Width * 4).CopyTo(frame.GetRow(i));
            return frame;
        }
        if (!SetCursorPos(x, y)) throw new IOException("无法定位滚动区域");
        await Task.Delay(150);
        var target = GetForegroundWindow();
        Bitmap? last = Frame(), whole = null;
        try
        {
            string status = "已到达长图上限";
            for (int i = 0; i < 40; i++)
            {
                if (!GetCursorPos(out var p) || p.X != x || p.Y != y || target != GetForegroundWindow())
                { status = "已停止滚动"; break; }
                mouse_event(0x0800, 0, 0, -120, 0);
                await Task.Delay(400);
                if (target != GetForegroundWindow()) { status = "窗口已切换"; break; }
                Bitmap? next = Frame();
                try
                {
                    int rows = Scrolling.Offset(last, next);
                    if (rows <= 0) { status = rows == 0 ? "已到底或区域未滚动" : "无法可靠拼接，请避开固定栏或动态内容"; break; }
                    int height = (whole ?? last).Height + rows;
                    if (height > 16000 || (long)height * next.Width > 24000000) break;
                    var combined = Scrolling.Append(whole ?? last, next, rows);
                    whole?.Dispose();
                    whole = combined;
                    last.Dispose();
                    last = next;
                    next = null;
                }
                finally { next?.Dispose(); }
            }
            return (whole, status);
        }
        catch { whole?.Dispose(); throw; }
        finally { last.Dispose(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CursorPoint { public int X, Y; }
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern bool GetCursorPos(out CursorPoint p);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern void mouse_event(uint flags, int x, int y, int delta, nuint info);
}
