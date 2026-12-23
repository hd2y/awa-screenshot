using System.Runtime.InteropServices;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Platform;
using AwAUI.UI;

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
    internal Action<Window, bool>? PresentPanel { get; init; }
    internal Action<bool>? ScrollMode { get; init; }
    internal string? StopGesture { get; init; }
    enum ScrollState { Off, Preparing, Running, Finish, Cancel }
    volatile ScrollState scrollState;
    internal void EndScroll(bool cancel = false)
    {
        if (scrollState is ScrollState.Running or ScrollState.Preparing)
            scrollState = cancel ? ScrollState.Cancel : ScrollState.Finish;
    }

    protected override void OnUnmount()
    {
        EndScroll(true);
        Doc.Dispose();
        longImage?.Dispose();
    }

    async void Scroll()
    {
        if (HostWindow is not { } host || busy) return;
        var region = Doc.Selection;
        if (longImage != null || Doc.HasMarks || region.Width < 64 || region.Height < 180)
        {
            warning = "请先框选至少 64 × 180 的滚动区域，再添加标注";
            Refresh();
            return;
        }
        var dispatcher = host.Host!.Dispatcher!;
        var ui = new UIThread(dispatcher);
        busy = true;
        scrollState = ScrollState.Preparing;
        Window? strip = null;
        var progress = new ScrollStrip { Stop = EndScroll };
        try
        {
            ScrollMode?.Invoke(true);
            bool automatic = OperatingSystem.IsWindows();
            var instructions = automatic ? "自动滚动，移动鼠标停止" : "隐藏后向下慢滚，停留 3 秒结束";
            if (StopGesture != null) instructions += $" · {StopGesture} 完成";
            for (int i = 2; i > 0; i--)
            {
                warning = $"{i} 秒后开始 · {instructions} · Esc 取消";
                Refresh();
                await Task.Delay(1000);
                await ui;
                if (host.IsClosed || scrollState != ScrollState.Preparing) { warning = "已取消滚动"; return; }
            }
            // Preserve the first visible content even if scrolling starts during the hide animation.
            using var initial = automatic ? null : Crop(Doc.Source, region);
            var display = host.Screens?.Primary;
            var area = new Rect(frame.X + region.X * scale, frame.Y + region.Y * scale,
                region.Width * scale, region.Height * scale).Offset(host.Position.X, host.Position.Y);
            host.Hide();
            scrollState = ScrollState.Running;
            if (PresentPanel != null && display != null && ScrollStrip.Place(display.WorkingArea, area) is { } slot)
            {
                strip = new Window(new WindowOptions
                {
                    Title = "滚动截图", Position = slot.TopLeft, Size = slot.Size, Decorations = WindowDecorations.None,
                    CanActivate = false, Topmost = true, ShowInTaskbar = false, Resizable = false
                }) { Content = progress };
                strip.Show();
                PresentPanel(strip, false);
            }
            await Task.Delay(200);
            void Report(string text) => dispatcher.Post(() =>
            {
                if (scrollState == ScrollState.Running && strip is { IsClosed: false }) progress.Message.Value = text;
            });
            var (result, message) = await Task.Run(() => Collect(region, initial, Report));
            await ui;
            if (host.IsClosed || scrollState == ScrollState.Cancel)
            {
                result?.Dispose();
                warning = "已取消滚动";
                return;
            }
            warning = message;
            if (result != null)
            {
                longImage = result;
                Doc.Dispose();
                Doc = new Document(result);
                Doc.SelectAll();
                if (OperatingSystem.IsMacOS() && display != null)
                {
                    var preview = LongPreview.WindowBounds(display.WorkingArea);
                    host.Resize(preview.Size);
                    host.Position = preview.TopLeft;
                }
            }
        }
        catch (Exception ex) { await ui; warning = "滚动失败 · " + ex.Message; }
        finally
        {
            await ui;
            scrollState = ScrollState.Off;
            strip?.Close();
            ScrollMode?.Invoke(false);
            busy = false;
            if (!host.IsClosed)
            {
                host.BringToFront();
                PresentPanel?.Invoke(host, true);
                canvas.Current?.Focus();
                Refresh();
            }
        }
    }

    static Bitmap Crop(Bitmap screen, Rect region)
    {
        if (region.Right > screen.Width || region.Bottom > screen.Height) throw new IOException("显示区域变化");
        var frame = new Bitmap(new((int)region.Width, (int)region.Height), screen.Format);
        for (int i = 0; i < frame.Height; i++)
            screen.GetRow((int)region.Y + i).Slice((int)region.X * 4, frame.Width * 4).CopyTo(frame.GetRow(i));
        return frame;
    }

    async Task<(Bitmap?, string)> Collect(Rect region, Bitmap? initial, Action<string> report)
    {
        int x = (int)region.Center.X, y = (int)region.Center.Y;
        Bitmap Frame()
        {
            using var screen = Capture();
            return Crop(screen, region);
        }
        if (scrollState != ScrollState.Running) return (null, "已停止滚动");
        bool automatic = OperatingSystem.IsWindows();
        if (automatic && !SetCursorPos(x, y)) throw new IOException("无法定位滚动区域");
        await Task.Delay(150);
        var target = automatic ? GetForegroundWindow() : 0;
        int misses = 0;
        var idle = System.Diagnostics.Stopwatch.StartNew();
        Bitmap? last = initial ?? Frame(), whole = null;
        try
        {
            string status = "已到达长图上限";
            for (int i = 0; i < 40;)
            {
                if (scrollState != ScrollState.Running) { status = "已结束滚动"; break; }
                if (automatic && (!GetCursorPos(out var p) || p.X != x || p.Y != y || target != GetForegroundWindow()))
                { status = "已停止滚动"; break; }
                if (automatic) mouse_event(0x0800, 0, 0, -120, 0);
                await Task.Delay(automatic ? 400 : 240);
                if (scrollState != ScrollState.Running) { status = "已结束滚动"; break; }
                if (automatic && target != GetForegroundWindow()) { status = "窗口已切换"; break; }
                Bitmap? next = Frame();
                try
                {
                    int rows = Scrolling.Offset(last, next);
                    if (!automatic && rows == 0)
                    {
                        misses = 0;
                        int seconds = (whole == null ? 8 : 3) - (int)idle.Elapsed.TotalSeconds;
                        if (seconds > 0)
                        {
                            report(whole == null ? $"请向下滚动 · {seconds}s" : $"{whole.Height} px · {seconds}s 后完成");
                            continue;
                        }
                    }
                    if (!automatic && rows < 0 && ++misses < 3 && idle.Elapsed.TotalSeconds < 8)
                    {
                        report("请放慢滚动速度");
                        continue;
                    }
                    if (rows <= 0)
                    {
                        status = rows < 0 ? (whole == null ? "未能拼接，请慢滚并避开固定栏" : "重叠不足 · 已保留成功拼接的部分")
                            : whole == null ? "未检测到滚动，请重试" : "已完成 · 滚轮浏览 · 空格切换全图";
                        break;
                    }
                    int height = (whole ?? last).Height + rows;
                    if (height > 16000 || (long)height * next.Width > 24000000) break;
                    var combined = Scrolling.Append(whole ?? last, next, rows);
                    whole?.Dispose();
                    whole = combined;
                    i++;
                    misses = 0;
                    idle.Restart();
                    report($"已拼接 {i} 次 · {height} px");
                    if (last != initial) last.Dispose();
                    last = next;
                    next = null;
                }
                finally { next?.Dispose(); }
            }
            if (whole == null && scrollState == ScrollState.Finish) status = "还没有新内容 · 请重新开始滚动";
            return (whole, status);
        }
        catch { whole?.Dispose(); throw; }
        finally { if (last != initial) last.Dispose(); }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct CursorPoint { public int X, Y; }
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern bool GetCursorPos(out CursorPoint p);
    [DllImport("user32")] static extern nint GetForegroundWindow();
    [DllImport("user32")] static extern void mouse_event(uint flags, int x, int y, int delta, nuint info);
}
