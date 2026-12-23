using AwAUI;
using AwAUI.Graphics;
using AwAUI.UI;

namespace Snap;

public sealed partial class Editor
{
    static readonly string[] Titles = ["移动选区", "矩形", "椭圆", "箭头", "画笔", "马赛克", "文字", "红色", "黄色", "蓝色", "绿色", "撤销", "保存 PNG", "贴到桌面", "取消 · Esc", "复制 · Enter"];
    static readonly Color[] Palette = [Color.Parse("#fa5151"), Color.Parse("#ffbc19"), Color.Parse("#2688ff"), Color.Parse("#07c160")];
    Rect bar;
    float cell;
    int Hit(Point p) => bar.Contains(p) ? (int)((p.X - bar.X) / cell) : -1;

    void Activate(int index)
    {
        switch (index)
        {
            case >= 0 and <= 6: Doc.Tool = Doc.Tool == (Tool)index ? Tool.Move : (Tool)index; break;
            case >= 7 and <= 10: Doc.Ink = Palette[index - 7]; break;
            case 11: Doc.Undo(); break;
            case 12: Finish(true); return;
            case 13: Pin(); return;
            case 14: HostWindow?.Close(); return;
            case 15: Finish(false); return;
        }
        Refresh();
    }

    void Toolbar(DrawingSurfacePaintContext ctx, Rect selection)
    {
        var dc = ctx.DrawingContext;
        var box = ctx.ContentBox;
        cell = Math.Min(36, (box.Width - 12) / Titles.Length);
        float width = cell * Titles.Length;
        float x = Math.Clamp(selection.Right - width, 6, box.Width - width - 5);
        float y = selection.Bottom + 56 < box.Bottom ? selection.Bottom + 9 :
                  selection.Top > 60 ? selection.Top - 53 : box.Bottom - 53;
        bar = new Rect(x, y, width, 44);
        dc.FillRoundRect(new RoundRect(bar.Offset(0, 2).Inflate(2), 10), Color.Black.WithAlpha(.16f));
        dc.FillRoundRect(new RoundRect(bar, 8), Color.White);
        int hover = Hit(cursor);
        for (int i = 0; i < Titles.Length; i++)
        {
            var center = new Point(x + cell * (i + .5f), y + 22);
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
            if (hover == i) Label(ctx, Titles[i], center.X, y > 40 ? y - 19 : y + 63);
        }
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
            case 15: Line(-8, 0, -3, 5); Line(-3, 5, 8, -6); break;
        }
    }
}
