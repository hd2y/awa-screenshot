using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using AwAUI.Text;

namespace Snap;

// View coordinates only. Cropping, marks and export always stay in source pixels.
internal sealed class LongPreview
{
    public bool Overview { get; private set; }
    public Rect Viewport { get; private set; }
    public Rect Toggle { get; private set; }
    public Rect Track { get; private set; }
    public Rect Thumb { get; private set; }
    public float Offset { get; private set; }
    float limit;
    float? grab;
    public bool Dragging => grab.HasValue;

    public static Rect WindowBounds(Rect work)
    {
        float width = Math.Min(1180, work.Width * .91f), height = Math.Min(1000, work.Height * .90f);
        return new(MathF.Round(work.Center.X - width / 2), MathF.Round(work.Center.Y - height / 2),
            MathF.Floor(width), MathF.Floor(height));
    }

    public Rect Layout(Rect box, int width, int height)
    {
        Viewport = new Rect(box.X + 20, box.Y + 56, Math.Max(1, box.Width - 40), Math.Max(1, box.Height - 136));
        Toggle = new Rect(box.Right - 120, box.Y + 10, 104, 34);
        float scale = Math.Min(1, Viewport.Width / width);
        if (Overview) scale = Math.Min(scale, Viewport.Height / height);
        float h = height * scale;
        Track = Thumb = default;
        if (!Overview)
        {
            limit = Math.Max(0, h - Viewport.Height);
            Scroll(0);
            if (limit > 0)
            {
                Track = new Rect(box.Right - 17, Viewport.Top, 14, Viewport.Height);
                float thumb = Math.Min(Track.Height, Math.Max(30, Track.Height * Track.Height / h));
                Thumb = new Rect(Track.X + 4, Track.Y + Offset / limit * (Track.Height - thumb), 6, thumb);
            }
        }
        return new Rect(Viewport.Center.X - width * scale / 2,
            Viewport.Y + Math.Max(0, (Viewport.Height - h) / 2) - (Overview ? 0 : Offset), width * scale, h);
    }

    public void ToggleFit() => Overview = !Overview;
    public void Scroll(float dy) => Offset = Math.Clamp(Offset + dy, 0, limit);
    public void Begin(float y)
    {
        grab = y >= Thumb.Y && y < Thumb.Bottom ? y - Thumb.Y : Thumb.Height / 2;
        Drag(y);
    }
    public void Drag(float y)
    {
        if (grab.HasValue && Track.Height > Thumb.Height)
            Offset = limit * Math.Clamp((y - Track.Top - grab.Value) / (Track.Height - Thumb.Height), 0, 1);
    }
    public void End() => grab = null;
}

public sealed partial class Editor
{
    readonly LongPreview preview = new();

    void PreviewChrome(DrawingSurfacePaintContext ctx)
    {
        var box = ctx.ContentBox;
        var dc = ctx.DrawingContext;
        var r = Doc.Selection;
        if (box.Width >= 640) Label(ctx, $"长图 · {r.Width} × {r.Height}", 95, 27);
        var hint = typing.Peek() ? "Enter 确认   ·   Esc 取消" :
            warning.Length > 0 ? warning : "滚轮浏览 · 空格切换视图 · Enter 复制";
        Label(ctx, hint, box.Center.X + (box.Width >= 640 ? 15 : -56), 27);
        var button = preview.Toggle;
        dc.FillRoundRect(new RoundRect(button, 7), Color.Parse("#077e56"));
        var title = ctx.TextEngine.CreateLayout(preview.Overview ? "适应宽度" : "查看全图", new ParagraphStyle
        {
            TextStyle = new TextStyle { FontSize = 14, Foreground = new SolidColorBrush(Color.White) }
        });
        title.Paint(dc, button.Center - new Point(title.Width / 2, title.Height / 2));
        if (!preview.Thumb.IsEmpty)
        {
            dc.FillRoundRect(new RoundRect(preview.Thumb, 3), Green);
        }
    }
}
