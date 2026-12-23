using System.Numerics;
using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
using AwAUI.Text;
using AwAUI.UI;

namespace Snap;

public sealed partial class Editor : Component
{
    public Document Doc { get; set; } = null!;
    public Func<Bitmap, Task<bool>>? ClipboardFallback { get; set; }
    public Action<string> Finished { get; set; } = null!;
    readonly Ref<Element> canvas = new();
    Rect frame;
    float scale = 1;
    Point cursor;
    string warning = "";
    bool busy;

    readonly State<bool> typing = new(false);
    readonly Ref<Element> input = new();
    TextEngine? textEngine;
    Point insertion;
    string draft = "";

    protected override string GlobalStyleSheet => """
        .editor {width:100%; height:100%; display:flex; position:relative; overflow:hidden;}
        .surface {width:100%; height:100%; min-width:0; min-height:0; background:#182025; cursor:crosshair;}
        .entry {position:absolute; width:280px; height:40px; padding:6px 10px; background:white;
            border:2px solid #07c160; border-radius:6px; color:#222; font-size:16px;}
        """;

    protected override Node Build()
    {
        var editing = typing.Value;
        UseEffect(() => { (editing ? input : canvas).Current?.Focus(); return null; }, editing);
        var root = new Div { Class = "editor" };
        root.Children.Add(new DrawingSurface(Paint)
        {
            Ref = canvas,
            TabIndex = 0,
            Class = "surface",
            Width = Doc.Source.Width,
            Height = Doc.Source.Height,
            OnPointerDown = Down,
            OnPointerMove = Move,
            OnPointerUp = Up,
            OnPointerCancel = _ => { Doc.CancelDrag(); Refresh(); },
            OnKeyDown = HandleKey
        });
        if (editing)
        {
            var point = frame.TopLeft + insertion * scale;
            int left = (int)Math.Max(0, Math.Min(point.X, frame.Right - 282));
            int top = (int)Math.Max(0, Math.Min(point.Y, frame.Bottom - 42));
            root.Children.Add(new Input
            {
                Ref = input,
                Class = "entry",
                Style = $"left:{left}px; top:{top}px;",
                Placeholder = "输入文字，按 Enter 确认",
                OnInput = e => draft = e.Value,
                OnKeyDown = e =>
                {
                    if (e.PhysicalKey is not (PhysicalKey.Enter or PhysicalKey.Escape)) return;
                    e.PreventDefault();
                    CommitText(e.PhysicalKey == PhysicalKey.Enter);
                }
            });
        }
        return root;
    }

    void CommitText(bool commit)
    {
        if (commit && textEngine != null) Doc.AddText(insertion, draft, textEngine, scale);
        typing.Value = false;
        draft = "";
        Refresh();
    }

    void Refresh() => (canvas.Current as DrawingSurfaceElement)?.InvalidatePaint();
    Point Pixel(Point p) => new(Math.Clamp(MathF.Round((p.X - frame.X) / scale), 0, Doc.Source.Width),
                              Math.Clamp(MathF.Round((p.Y - frame.Y) / scale), 0, Doc.Source.Height));

    void Down(PointerEvent e)
    {
        if (busy || Doc.Dragging || frame.IsEmpty) return;
        if (typing.Peek()) { CommitText(true); return; }
        warning = "";
        cursor = e.Position;
        if (e.Button == PointerButtons.Right) { Back(); return; }
        if (e.Button != PointerButtons.Left) return;
        if (bar.Contains(cursor)) { Activate(Hit(cursor)); return; }
        if (!frame.Inflate(5).Contains(cursor)) return;
        if (e.ClickCount == 2 && Doc.Tool == Tool.Move && Doc.Selection.Contains(Pixel(cursor)))
        { Finish(false); return; }
        if (Doc.Tool == Tool.Text && Doc.Selection.Contains(Pixel(cursor)))
        {
            insertion = Pixel(cursor);
            typing.Value = true;
            return;
        }
        e.CurrentTarget?.SetPointerCapture(e.PointerId);
        Doc.Begin(Pixel(cursor), scale);
        Refresh();
    }

    void Move(PointerEvent e)
    {
        if (busy) return;
        int old = Hit(cursor);
        cursor = e.Position;
        if (Doc.Dragging) Doc.Update(Pixel(cursor));
        else if (!Doc.Selection.IsEmpty && old == Hit(cursor)) return;
        Refresh();
    }

    void Up(PointerEvent e)
    {
        if (!Doc.Dragging || e.Button != PointerButtons.Left) return;
        e.CurrentTarget?.ReleasePointerCapture(e.PointerId);
        Doc.End(Pixel(e.Position));
        Refresh();
    }

    void Back()
    {
        if (Doc.Selection.IsEmpty) HostWindow?.Close();
        else { Doc.Reset(); Refresh(); }
    }

    void HandleKey(KeyEvent e)
    {
        if (busy) return;
        if (e.PhysicalKey == PhysicalKey.Escape) { HostWindow?.Close(); return; }
        if (Doc.Dragging) return;
        if (e.PhysicalKey == PhysicalKey.Enter) Finish(false);
        if ((e.Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) == 0) return;
        switch (e.PhysicalKey)
        {
            case PhysicalKey.KeyA: Doc.SelectAll(); break;
            case PhysicalKey.KeyZ: Doc.Undo(); break;
            case PhysicalKey.KeyC: Finish(false); return;
            case PhysicalKey.KeyS: Finish(true, e.Modifiers.HasFlag(KeyModifiers.Shift)); return;
        }
        Refresh();
    }

    async void Finish(bool save, bool quick = false)
    {
        var window = HostWindow;
        if (busy || window == null || Doc.Selection.IsEmpty) return;
        var ui = new UIThread(window.Host!.Dispatcher!);
        busy = true;
        try
        {
            using var result = Doc.Export();
            if (save)
            {
                var name = $"AwAScreenshot-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png";
                window.Topmost = false;
                var picker = quick ? PickerResult<StorageFile>.Unsupported() : await Platform.Files.PickSaveFileAsync(new FilePickerOptions
                {
                    Title = "保存截图",
                    SuggestedFileName = name,
                    DefaultExtension = "png",
                    FileTypes = { new FilePickerFileType("PNG") { Patterns = { "*.png" }, MimeTypes = { "image/png" } } }
                });
                await ui;
                if (window.IsClosed) return;
                if (picker.Status == PickerStatus.Cancelled)
                {
                    if (OperatingSystem.IsLinux()) warning = "未选择文件 · Ctrl + Shift + S 可直接保存到图片目录";
                    return;
                }
                if (picker.IsOk && picker.Value is { } file)
                {
                    await using (var stream = await file.OpenWriteAsync())
                        await stream.WriteAsync(PngCodec.Encode(result));
                    await ui;
                    Finished("已保存 · " + file.Name);
                }
                else if (picker.Status == PickerStatus.Unsupported)
                {
                    var folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
                    if (folder.Length == 0) folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Pictures");
                    Directory.CreateDirectory(folder);
                    PngCodec.Save(result, Path.Combine(folder, name));
                    Finished("已保存到图片目录 · " + name);
                }
                else throw new IOException("保存失败，请重试");
            }
            else
            {
                var clipboard = Platform.Clipboard;
                bool copied = clipboard.IsSupported && await clipboard.SetImageAsync(result);
                if (!copied && ClipboardFallback != null) copied = await ClipboardFallback(result);
                if (!copied)
                    throw new IOException("剪贴板不可用，请改用保存");
                await ui;
                Finished($"已复制到剪贴板 · {result.Width} × {result.Height}");
            }
            window.Close();
        }
        catch (Exception ex) { await ui; warning = ex.Message; }
        finally
        {
            await ui;
            busy = false;
            if (!window.IsClosed) { window.Topmost = true; canvas.Current?.Focus(); Refresh(); }
        }
    }

    static readonly Color Green = Color.Parse("#07c160");
    static readonly Color Dark = Color.FromRgba(22, 29, 33, 235);
    static readonly Color Shade = Color.FromRgba(7, 13, 18, 119);

    void Paint(DrawingSurfacePaintContext ctx)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        textEngine = ctx.TextEngine;
        var src = Doc.Source;
        scale = Math.Min(box.Width / src.Width, box.Height / src.Height);
        if (scale <= 0) return;
        var origin = box.Center - new Point(src.Width, src.Height) * (scale / 2);
        frame = new(origin.X, origin.Y, src.Width * scale, src.Height * scale);
        dc.Save();
        dc.Translate(origin.X, origin.Y);
        dc.Transform(Matrix3x2.CreateScale(scale));
        Doc.Draw(dc);
        dc.Restore();
        bar = default;
        var r = Doc.Selection;
        if (r.IsEmpty)
        {
            dc.FillRect(box, Shade);
            Label(ctx, OperatingSystem.IsMacOS() ? "拖动框选   ·   ⌘ + A 全屏   ·   Esc 退出" :
                "拖动框选   ·   Ctrl + A 全屏   ·   Esc 退出", box.Center.X, box.Top + 34);
            if (!Doc.Dragging && frame.Contains(cursor)) Magnifier(ctx);
            return;
        }
        var view = new Rect(origin.X + r.X * scale, origin.Y + r.Y * scale, r.Width * scale, r.Height * scale);
        dc.FillRect(Rect.FromLTRB(box.X, box.Y, box.Right, view.Y), Shade);
        dc.FillRect(Rect.FromLTRB(box.X, view.Bottom, box.Right, box.Bottom), Shade);
        dc.FillRect(Rect.FromLTRB(box.X, view.Y, view.X, view.Bottom), Shade);
        dc.FillRect(Rect.FromLTRB(view.Right, view.Y, box.Right, view.Bottom), Shade);
        dc.StrokeRect(view, Green, new Stroke(2));
        foreach (var h in Document.Handles(view))
        {
            dc.FillCircle(h, 4.5f, Color.White);
            dc.FillCircle(h, 3.5f, Green);
        }
        Label(ctx, $"{r.Width} × {r.Height}", view.Left + 49, view.Y > 36 ? view.Y - 19 : view.Y + 20);
        if (!Doc.Dragging) Toolbar(ctx, view);
        if (warning.Length != 0) Label(ctx, warning, box.Center.X, box.Center.Y);
    }

    static void Label(DrawingSurfacePaintContext ctx, string text, float x, float y)
    {
        var layout = ctx.TextEngine.CreateLayout(text, new ParagraphStyle
        {
            TextStyle = new TextStyle { FontSize = 13, Foreground = new SolidColorBrush(Color.White) }
        });
        float w = layout.Width + 22;
        x = Math.Clamp(x, w / 2, Math.Max(w / 2, ctx.ContentBox.Width - w / 2));
        ctx.DrawingContext.FillRoundRect(new RoundRect(new Rect(x - w / 2, y - 14, w, 28), 6), Dark);
        layout.Paint(ctx.DrawingContext, new Point(x - layout.Width / 2, y - layout.Height / 2));
    }

    void Magnifier(DrawingSurfacePaintContext ctx)
    {
        var p = Pixel(cursor);
        int x = Math.Min((int)p.X, Doc.Source.Width - 1), y = Math.Min((int)p.Y, Doc.Source.Height - 1);
        var dc = ctx.DrawingContext;
        float left = cursor.X + (cursor.X + 147 < frame.Right ? 19 : -140);
        float top = cursor.Y + (cursor.Y + 147 < frame.Bottom ? 19 : -140);
        dc.FillRoundRect(new RoundRect(new Rect(left, top, 121, 119), 7), Dark);
        var area = new Rect(left + 1, top + 1, 119, 91);
        dc.Save(); dc.ClipRect(area);
        dc.DrawImage(Doc.Source, new Rect(area.X + (8 - x) * 7, area.Y + (6 - y) * 7, Doc.Source.Width * 7, Doc.Source.Height * 7), ImageSampling.Nearest);
        dc.Restore();
        dc.StrokeRect(new Rect(area.Center.X - 4, area.Center.Y - 4, 8, 8), Green, new Stroke(2));
        var c = Doc.Source.GetPixel(x, y);
        Label(ctx, $"#{(int)Math.Round(c.R * 255):X2}{(int)Math.Round(c.G * 255):X2}{(int)Math.Round(c.B * 255):X2}", area.Center.X, top + 105);
    }
}
