using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;
using AwAUI.Text;

namespace Snap;

public sealed partial class Editor
{
    static readonly string[] Titles = ["移动选区或标注 · 双击改字", "矩形", "椭圆", "箭头", "画笔", "马赛克", "文字", "红色", "黄色", "蓝色", "绿色", "撤销", "另存 PNG · Ctrl+S", "贴到桌面", "取消 · Esc", "复制 · Enter", "调色盘", "减小笔宽 / 字号", "增大笔宽 / 字号", "滚动截图", "删除标注 · Del", "快速保存到设置目录 · Ctrl+Shift+S", "像素化", "模糊", "黑色遮挡"];
    static readonly Color[] Palette = [Color.Parse("#fa5151"), Color.Parse("#ffbc19"), Color.Parse("#2688ff"), Color.Parse("#07c160")];
    static readonly int[] Order = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 16, 17, 18, 11, 20, 19, 13, 21, 12, 14, 15];
    static readonly int[] MaskOrder = [0, 1, 2, 3, 4, 5, 6, 22, 22, 23, 23, 24, 24, 17, 18, 11, 20, 19, 13, 21, 12, 14, 15];
    static readonly int[] PreviewOrder = Order.Where(i => i != 19).ToArray();
    static readonly int[] PreviewMaskOrder = MaskOrder.Where(i => i != 19).ToArray();
    int[] Slots => longImage == null ? (Doc.MaskActive ? MaskOrder : Order)
        : (Doc.MaskActive ? PreviewMaskOrder : PreviewOrder);
    Rect bar;
    float cell;
    int Hit(Point p) => bar.Contains(p) && cell > 0 ? Slots[Math.Min(Slots.Length - 1, (int)((p.X - bar.X) / cell))] : -1;

    void Activate(int index)
    {
        switch (index)
        {
            case >= 0 and <= 6: Doc.Choose(Doc.Tool == (Tool)index ? Tool.Move : (Tool)index); break;
            case >= 7 and <= 10: Doc.Style(Palette[index - 7], Doc.Thickness); break;
            case 11: Doc.Undo(); break;
            case 12: Finish(true); return;
            case 13: Pin(); return;
            case 14: HostWindow?.Close(); return;
            case 15: Finish(false); return;
            case 16: pickerOpen = true; break;
            case 17: case 18: Doc.Style(Doc.Ink, Doc.Thickness + (index == 17 ? -1 : 1)); break;
            case 19: Scroll(); return;
            case 20: Doc.Delete(); break;
            case >= 22 and <= 24: Doc.SetEffect((MaskEffect)(index - 22)); break;
            case 21: Finish(true, true); return;
        }
        Refresh();
    }

    void Toolbar(DrawingSurfacePaintContext ctx, Rect selection)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        var slots = Slots;
        cell = Math.Min(36, (box.Width - 12) / slots.Length);
        float width = cell * slots.Length;
        float x = Math.Clamp(selection.Right - width, 6, Math.Max(6, box.Width - width - 5));
        float y = selection.Bottom + 56 < box.Bottom ? selection.Bottom + 9 :
                  selection.Top > 60 ? selection.Top - 53 : box.Bottom - 53;
        if (longImage != null) { x = box.Center.X - width / 2; y = box.Bottom - 62; }
        else if (OperatingSystem.IsMacOS()) y = Math.Clamp(y, 42, Math.Max(42, box.Bottom - 78));
        bar = new Rect(x, y, width, 44);
        dc.FillRoundRect(new RoundRect(bar.Offset(0, 2).Inflate(2), 10), Color.Black.WithAlpha(.16f));
        dc.FillRoundRect(new RoundRect(bar, 8), Color.White);
        int hover = Hit(cursor);
        for (int slot = 0; slot < slots.Length; slot++)
        {
            int i = slots[slot];
            if (i >= 22)
            {
                float left = x + cell * slot;
                var activeEffect = (int)Doc.Effect == i - 22;
                dc.FillRoundRect(new RoundRect(new Rect(left + 1, y + 6, cell * 2 - 2, 32), 6),
                    activeEffect ? Color.Parse("#d6f9e9") : hover == i ? Color.Parse("#edf2f1") : Color.White);
                var title = ctx.TextEngine.CreateLayout(Titles[i], new ParagraphStyle
                {
                    TextStyle = new TextStyle { FontSize = Math.Min(13, cell * .44f),
                        Foreground = new SolidColorBrush(Color.Parse(activeEffect ? "#007947" : "#303b38")) }
                });
                title.Paint(dc, new Point(left + cell - title.Width / 2, y + 22 - title.Height / 2));
                slot++;
                continue;
            }
            var center = new Point(x + cell * (slot + .5f), y + 22);
            dc.Save();
            dc.Translate(center.X, center.Y);
            if (i is 7 or 11 or 14) dc.FillRect(new Rect(-cell / 2, -10, 1, 20), Color.Parse("#e6e8ea"));
            float ratio = Math.Min(1, cell / 34);
            dc.Transform(System.Numerics.Matrix3x2.CreateScale(ratio));
            bool active = (int)Doc.Tool == i;
            if (i == hover || active)
                dc.FillRoundRect(new RoundRect(new Rect(-15, -15, 30, 30), 6), active ? Color.Parse("#e6f9ee") : Color.Parse("#f1f3f4"));
            var ink = active || i == 15 ? Green : i == 11 && !Doc.CanUndo ? Color.Parse("#c4c8cc") : Color.Parse("#353c42");
            Icon(dc, i, ink);
            dc.Restore();
            if (!pickerOpen && hover == i) Label(ctx, i is 17 or 18 && Doc.MaskActive ? $"遮挡强度 · {Doc.Thickness}" : Titles[i] + (i is 17 or 18 ? $" · {Doc.Thickness} px" : ""), center.X, y > 40 ? y - 19 : y + 63);
        }
        if (pickerOpen) DrawPicker(dc);
    }

    bool pickerOpen;
    Rect picker;
    static Color ShadeAt(int x, int y)
    {
        float h = x / 6f;
        float v = Math.Min(1, (16 - y) / 8f);
        float s = Math.Min(1, y / 8f);
        byte Channel(int n)
        {
            float k = (n + h) % 6;
            return (byte)(255 * v * (1 - s * Math.Clamp(Math.Min(k, 4 - k), 0, 1)));
        }
        return Color.FromRgba(Channel(5), Channel(3), Channel(1), 255);
    }

    void DrawPicker(DrawingContext dc)
    {
        picker = new Rect(Math.Max(6, bar.Center.X - 180), bar.Y >= 185 ? bar.Y - 180 : bar.Bottom + 10, 360, 170);
        dc.FillRoundRect(new RoundRect(picker.Inflate(5), 6), Color.White);
        for (int x = 0; x < 36; x++)
            for (int y = 0; y <= 16; y++)
                dc.FillRect(new Rect(picker.X + x * 10, picker.Y + y * 10, 10, 10), ShadeAt(x, y));
    }

    void Pick(Point p)
    {
        if (picker.Contains(p)) Doc.Style(ShadeAt((int)(p.X - picker.X)/10, (int)(p.Y - picker.Y)/10), Doc.Thickness);
        pickerOpen = false;
        Refresh();
    }

    void Icon(DrawingContext dc, int i, Color ink)
    {
        var stroke = new Stroke(i == 15 ? 2.8f : 1.8f, StrokeCap.Round, StrokeJoin.Round);
        void Line(float a, float b, float c, float d) => dc.DrawLine(new Point(a, b), new Point(c, d), ink, stroke);
        switch (i)
        {
            case 0:
                for (int n = 0; n < 4; n++)
                {
                    Line(0, 0, 0, -9); Line(-3, -6, 0, -9); Line(3, -6, 0, -9);
                    dc.Transform(System.Numerics.Matrix3x2.CreateRotation(MathF.PI / 2));
                }
                break;
            case 1: dc.StrokeRect(new Rect(-8, -6, 16, 12), ink, stroke); break;
            case 2: dc.StrokePath(VectorPath.FromEllipse(new Rect(-8, -7, 16, 14)), ink, stroke); break;
            case 3: Line(-7, 7, 7, -7); Line(0, -7, 7, -7); Line(7, -7, 7, 0); break;
            case 4:
                dc.StrokePath(new PathBuilder().MoveTo(-8, 8).LineTo(-7, 3).LineTo(4, -8).LineTo(8, -4).LineTo(-3, 7).Close().ToPath(), ink, stroke);
                Line(1, -5, 5, -1); break;
            case 5:
                for (int n = 0; n < 9; n++) dc.FillRect(new Rect(n % 3 * 6 - 8, n / 3 * 6 - 8, 5, 5), ink.WithAlpha(n % 2 == 0 ? 1 : .35f));
                break;
            case 6: Line(-7, -7, 7, -7); Line(0, -7, 0, 7); Line(-3, 7, 3, 7); break;
            case >= 7 and <= 10:
                var swatch = Palette[i - 7];
                if (swatch == Doc.Ink) dc.StrokePath(VectorPath.FromEllipse(new Rect(-10, -10, 20, 20)), swatch, stroke);
                dc.FillCircle(Point.Zero, 7, swatch); break;
            case 11:
                dc.StrokePath(new PathBuilder().MoveTo(-8, -3).LineTo(2, -3).QuadTo(new Point(9, -3), new Point(8, 7)).ToPath(), ink, stroke);
                Line(-8, -3, -3, -8); Line(-8, -3, -3, 2); break;
            case 12: Line(0, -9, 0, 3); Line(-5, -2, 0, 3); Line(5, -2, 0, 3); Line(-8, 4, -8, 8); Line(-8, 8, 8, 8); Line(8, 8, 8, 4); break;
            case 13:
                dc.Transform(System.Numerics.Matrix3x2.CreateRotation(.62f));
                Line(-5, -8, 5, -8); Line(-4, -8, -4, -2); Line(4, -8, 4, -2);
                Line(-4, -2, -7, 2); Line(4, -2, 7, 2); Line(-7, 2, 7, 2); Line(0, 2, 0, 9); break;
            case 14: Line(-6, -6, 6, 6); Line(-6, 6, 6, -6); break;
            case 16:
                dc.FillCircle(Point.Zero, 10, ink);
                dc.FillCircle(Point.Zero, 8, Doc.Ink); break;
            case 17: case 18:
                Line(-7, 0, 7, 0); if (i == 18) Line(0,-7,0,7); break;
            case 19:
                dc.StrokeRect(new Rect(-8,-10,16,20), ink, stroke);
                Line(0,-6,0,5); Line(-4,1,0,5); Line(4,1,0,5); break;
            case 21:
                dc.StrokeRect(new Rect(-8, -8, 16, 16), ink, stroke);
                Line(-4,-8,-4,-3); Line(-4,-3,4,-3); Line(4,-3,4,-8);
                dc.StrokeRect(new Rect(-4, 2, 8, 6), ink, stroke); break;
            case 20:
                Line(-8,-6,8,-6); Line(-3,-9,3,-9);
                Line(-6,-6,-5,8); Line(-5,8,5,8); Line(5,8,6,-6); break;
            case 15: Line(-8, 0, -3, 5); Line(-3, 5, 8, -6); break;
        }
    }
}
