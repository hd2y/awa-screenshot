using AwAUI;
using AwAUI.Graphics;
using AwAUI.Render;
using AwAUI.Text;

namespace Snap;

public enum Tool { Move, Rectangle, Ellipse, Arrow, Pen, Mosaic, Text }

// All geometry lives in original pixels. The view alone knows about display scaling.
public sealed class Document(Bitmap source)
{
    public Bitmap Source => source;
    public Rect Selection { get; private set; }
    public Tool Tool { get; set; }
    public Color Ink { get; set; } = Color.Parse("#fa5151");
    public bool Dragging => drag != Drag.None;
    public bool CanUndo => marks.Count > 0;
    enum Drag { None, Select, Move, Resize, Draw }
    Drag drag;
    Point start;
    Rect original;
    int edge;
    readonly List<Mark> marks = [];

    public void Reset()
    {
        marks.Clear();
        Tool = Tool.Move;
        Selection = default;
        drag = Drag.None;
    }

    public void SelectAll()
    {
        if (!Dragging) Selection = new(0, 0, source.Width, source.Height);
    }

    public void Undo()
    {
        if (CanUndo && !Dragging) marks.RemoveAt(marks.Count - 1);
    }

    public static Point[] Handles(Rect r) => [r.TopLeft, new(r.Center.X, r.Y), r.TopRight,
        new(r.Right,r.Center.Y), r.BottomRight, new(r.Center.X,r.Bottom), r.BottomLeft, new(r.X,r.Center.Y)];

    public void AddText(Point point, string text, TextEngine engine, float scale)
    {
        if (string.IsNullOrWhiteSpace(text) || !Selection.Contains(point)) return;
        var layout = engine.CreateLayout(text, new ParagraphStyle
        {
            TextStyle = new TextStyle { FontSize = 20 / scale, Foreground = new SolidColorBrush(Ink) }
        }, Selection.Right - point.X);
        marks.Add(new Mark(Tool.Text, Ink, 0, point) { Label = layout });
    }

    public void Begin(Point p, float scale)
    {
        if (Dragging) return;
        original = Selection;
        start = p;
        edge = Array.FindIndex(Handles(original), h => (h - p).Length * scale <= 6);
        if (!original.IsEmpty && edge >= 0) drag = Drag.Resize;
        else if (!original.Contains(p))
        {
            Reset();
            drag = Drag.Select;
        }
        else if (Tool == Tool.Move) drag = Drag.Move;
        else
        {
            marks.Add(new Mark(Tool, Ink, 3 / scale, p));
            drag = Drag.Draw;
        }
    }

    public void Update(Point p)
    {
        switch (drag)
        {
            case Drag.Select: Selection = Bounds(start, p); break;
            case Drag.Resize:
                var a = new Point(edge is 0 or 6 or 7 ? p.X : original.Left, edge is 0 or 1 or 2 ? p.Y : original.Top);
                var b = new Point(edge is 2 or 3 or 4 ? p.X : original.Right, edge is 4 or 5 or 6 ? p.Y : original.Bottom);
                Selection = Bounds(a, b);
                break;
            case Drag.Move:
                Selection = original.Offset(Math.Clamp(p.X - start.X, -original.X, source.Width - original.Right),
                    Math.Clamp(p.Y - start.Y, -original.Y, source.Height - original.Bottom));
                break;
            case Drag.Draw: marks[^1].Extend(p); break;
        }
    }

    public void CancelDrag()
    {
        if (drag == Drag.Draw) marks.RemoveAt(marks.Count - 1);
        if (drag is Drag.Move or Drag.Resize) Selection = original;
        if (drag == Drag.Select) Selection = default;
        drag = Drag.None;
    }

    public void End(Point p)
    {
        Update(p);
        if (drag == Drag.Draw && marks[^1].Empty) marks.RemoveAt(marks.Count - 1);
        if (drag == Drag.Resize && Selection.IsEmpty) Selection = original;
        drag = Drag.None;
    }

    static Rect Bounds(Point a, Point b) => Rect.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    public void Draw(DrawingContext dc)
    {
        dc.DrawImage(source, new Rect(0, 0, source.Width, source.Height));
        if (marks.Count == 0) return;
        dc.Save();
        dc.ClipRect(Selection);
        foreach (var mark in marks) mark.Draw(dc, source);
        dc.Restore();
    }

    public Bitmap Export()
    {
        if (Selection.IsEmpty) throw new InvalidOperationException("请先框选区域");
        using var dc = new DrawingContext();
        dc.Translate(-Selection.X, -Selection.Y);
        Draw(dc);
        using var backend = new SoftwareRenderBackend();
        using var target = (BitmapRenderTarget)backend.CreateOffscreenTarget(new((int)Selection.Width, (int)Selection.Height), 1);
        target.Render(dc.Finish(), new RenderOptions(Color.Transparent));
        var output = new Bitmap(target.Bitmap.Size, target.Bitmap.Format);
        target.Bitmap.CopyTo(output);
        return output;
    }

    sealed class Mark(Tool tool, Color ink, float width, Point first)
    {
        readonly Point origin = first;
        Point end = first;
        readonly PathBuilder pen = new PathBuilder().MoveTo(first);
        public TextLayout? Label { get; init; }
        public bool Empty => tool != Tool.Pen && (end == origin || (tool != Tool.Arrow && Bounds(origin, end).IsEmpty));
        public void Extend(Point p)
        {
            if (tool == Tool.Pen && p != end) pen.LineTo(p);
            end = p;
        }

        public void Draw(DrawingContext dc, Bitmap image)
        {
            var stroke = new Stroke(width, StrokeCap.Round, StrokeJoin.Round);
            var box = Bounds(origin, end);
            switch (tool)
            {
                case Tool.Text: Label?.Paint(dc, origin); break;
                case Tool.Rectangle: dc.StrokeRect(box, ink, stroke); break;
                case Tool.Ellipse: dc.StrokePath(VectorPath.FromEllipse(box), ink, stroke); break;
                case Tool.Pen:
                    dc.FillCircle(origin, width / 2, ink);
                    dc.StrokePath(pen.ToPath(), ink, stroke);
                    break;
                case Tool.Arrow when origin != end:
                    var d = end - origin;
                    var v = d * Math.Min(.5f, 5 * width / d.Length);
                    var normal = new Point(-v.Y, v.X) * .45f;
                    dc.DrawLine(origin, end - v * .7f, ink, stroke);
                    dc.FillPath(new PathBuilder().MoveTo(end).LineTo(end - v + normal).LineTo(end - v - normal).Close().ToPath(), ink);
                    break;
                case Tool.Mosaic:
                    int step = Math.Max(10, (int)(width * 5));
                    for (int y = (int)box.Y; y < box.Bottom; y += step)
                        for (int x = (int)box.X; x < box.Right; x += step)
                            dc.FillRect(box.Intersect(new Rect(x, y, step, step)), image.GetPixel(x, y));
                    break;
            }
        }
    }
}
