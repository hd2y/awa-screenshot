using AwAUI;
using AwAUI.Graphics;
using AwAUI.Render;
using AwAUI.Text;

namespace Snap;

public enum MaskEffect { Pixelate, Blur, Solid }
public enum Tool { Move, Rectangle, Ellipse, Arrow, Pen, Mosaic, Text }

// All geometry lives in original pixels. The view alone knows about display scaling.
public sealed class Document(Bitmap source) : IDisposable
{
    public Bitmap Source => source;
    public Rect Selection { get; private set; }
    public Tool Tool { get; private set; }
    public void Choose(Tool tool) { Tool = tool; selected = -1; }
    public MaskEffect Effect { get; private set; }
    public bool MaskActive => selected >= 0 ? marks[selected].Kind == Tool.Mosaic : Tool == Tool.Mosaic;
    public void SetEffect(MaskEffect effect)
    {
        Effect = effect;
        if (selected < 0 || marks[selected].Kind != Tool.Mosaic || marks[selected].Effect == effect) return;
        Remember();
        marks[selected] = marks[selected] with { Effect = effect };
    }

    public void Deselect() => selected = -1;
    public void Nudge(int dx, int dy)
    {
        if (selected < 0 || Dragging) return;
        moving = marks[selected];
        start = Point.Zero;
        drag = Drag.Object;
        End(new Point(dx, dy));
    }

    public int Thickness { get; private set; } = 3;
    int selected = -1;
    Mark? moving;
    public Point[] Endpoints => selected >= 0 && marks[selected].Kind is Tool.Rectangle or Tool.Ellipse or Tool.Arrow or Tool.Mosaic
        ? [marks[selected].Origin, marks[selected].End] : [];
    readonly Stack<Mark[]> history = new();
    public bool HasMarks => marks.Count > 0;
    public Rect? Highlight => selected < 0 ? null : marks[selected].Area;
    public string? SelectedText => selected < 0 ? null : marks[selected].Text;
    public Point TextOrigin => marks[selected].Origin;
    void Remember() => history.Push(marks.ToArray());

    public void Style(Color color, int thickness)
    {
        thickness = Math.Clamp(thickness, 1, 16);
        if (Ink == color && Thickness == thickness) return;
        Ink = color;
        Thickness = thickness;
        if (selected < 0) return;
        Remember();
        marks[selected] = marks[selected] with { Ink = Ink, Thickness = Thickness };
    }

    public void Delete()
    {
        if (selected < 0 || Dragging) return;
        Remember();
        marks.RemoveAt(selected);
        selected = -1;
    }
    public Color Ink { get; set; } = Color.Parse("#fa5151");
    public bool Dragging => drag != Drag.None;
    public bool CanUndo => history.Count > 0;
    enum Drag { None, Select, Move, Resize, Object, Endpoint, Draw }
    Drag drag;
    Point start;
    Rect original;
    int edge;
    readonly List<Mark> marks = [];

    public void Reset()
    {
        marks.Clear();
        history.Clear();
        selected = -1;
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
        if (!CanUndo || Dragging) return;
        marks.Clear();
        marks.AddRange(history.Pop());
        selected = -1;
    }

    public static Point[] Handles(Rect r) => [r.TopLeft, new(r.Center.X, r.Y), r.TopRight,
        new(r.Right,r.Center.Y), r.BottomRight, new(r.Center.X,r.Bottom), r.BottomLeft, new(r.X,r.Center.Y)];

    public void AddText(Point point, string text, TextEngine engine, float scale)
    {
        if (string.IsNullOrWhiteSpace(text) || !Selection.Contains(point)) return;
        Remember();
        if (SelectedText != null) marks[selected] = marks[selected] with { Text = text };
        else marks.Add(TextMark(point, text, engine, scale));
        selected = -1;
    }

    Mark TextMark(Point point, string text, TextEngine engine, float scale) =>
        new(Tool.Text, Ink, Thickness, scale, point, point) { Text = text, Engine = engine, Wrap = Selection.Right - point.X };

    public void Preview(DrawingContext dc, Point point, string text, TextEngine engine, float scale)
    {
        dc.Save();
        dc.ClipRect(Selection);
        var mark = SelectedText != null ? marks[selected] with { Text = text } : TextMark(point, text, engine, scale);
        mark.Draw(dc);
        dc.Restore();
    }

    public bool SelectMark(Point p, float scale)
    {
        selected = marks.FindLastIndex(m => m.Hit(p, 5 / scale));
        if (selected < 0) return false;
        Ink = marks[selected].Ink;
        Thickness = marks[selected].Thickness;
        if (marks[selected].Kind == Tool.Mosaic) Effect = marks[selected].Effect;
        return true;
    }

    public void Begin(Point p, float scale, bool forceDraw = false)
    {
        if (Dragging) return;
        int handle = Array.FindIndex(Endpoints, h => (h - p).Length * scale <= 6);
        if (!forceDraw && handle >= 0)
        {
            moving = marks[selected];
            edge = handle;
            drag = Drag.Endpoint;
            return;
        }
        selected = -1;
        original = Selection;
        start = p;
        edge = Array.FindIndex(Handles(original), h => (h - p).Length * scale <= 6);
        if (!original.IsEmpty && edge >= 0) drag = Drag.Resize;
        else if (!original.Contains(p))
        {
            Reset();
            drag = Drag.Select;
        }
        else if (!forceDraw && SelectMark(p, scale))
        {
            moving = marks[selected];
            drag = Drag.Object;
        }
        else if (Tool == Tool.Move) drag = Drag.Move;
        else if (Tool != Tool.Text)
        {
            Remember();
            marks.Add(new Mark(Tool, Ink, Thickness, scale, p, p) { Effect = Effect });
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
            case Drag.Endpoint:
                marks[selected] = edge == 0 ? moving! with { Origin = p } : moving! with { End = p };
                break;
            case Drag.Object:
                var delta = p - start;
                var initial = moving!;
                var area = initial.Area;
                var shift = new Point(Math.Clamp(delta.X, -area.Left, Math.Max(-area.Left, source.Width - area.Right)),
                    Math.Clamp(delta.Y, -area.Top, Math.Max(-area.Top, source.Height - area.Bottom)));
                marks[selected] = initial with { Origin = initial.Origin + shift, End = initial.End + shift };
                break;
            case Drag.Draw: marks[^1] = marks[^1].Extend(p); break;
        }
    }

    public void CancelDrag()
    {
        if (drag == Drag.Draw) { marks.RemoveAt(marks.Count - 1); history.Pop(); }
        if (drag is Drag.Object or Drag.Endpoint) marks[selected] = moving!;
        if (drag is Drag.Move or Drag.Resize) Selection = original;
        if (drag == Drag.Select) Selection = default;
        drag = Drag.None;
    }

    public void End(Point p)
    {
        Update(p);
        if (drag == Drag.Draw && marks[^1].Empty) { CancelDrag(); return; }
        if (drag == Drag.Endpoint && marks[selected].Empty) { CancelDrag(); return; }
        if (drag is Drag.Object or Drag.Endpoint && marks[selected] != moving!)
        {
            var before = marks.ToArray();
            before[selected] = moving!;
            history.Push(before);
        }
        if (drag == Drag.Resize && Selection.IsEmpty) Selection = original;
        drag = Drag.None;
    }

    static Rect Bounds(Point a, Point b) => Rect.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    public void Draw(DrawingContext dc, bool editing = false)
    {
        dc.DrawImage(source, new Rect(0, 0, source.Width, source.Height));
        foreach (var old in masks.Keys.Where(m => !marks.Exists(current => ReferenceEquals(current, m))).ToArray())
        {
            masks[old].Dispose();
            masks.Remove(old);
        }
        if (marks.Count == 0) return;
        dc.Save();
        dc.ClipRect(Selection);
        for (int i = 0; i < marks.Count; i++)
        {
            if (editing && i == selected) continue;
            var mark = marks[i];
            if (mark.Kind != Tool.Mosaic) mark.Draw(dc);
            else if (!mark.Area.IsEmpty)
            {
                if (mark.Effect == MaskEffect.Solid) dc.FillRect(mark.Area, Color.Black);
                else
                {
                    if (!masks.TryGetValue(mark, out var grid))
                        masks[mark] = grid = PixelGrid(mark.Area, Math.Max(3, (int)(mark.Thickness * 4 / mark.Scale)));
                    dc.DrawImage(grid, mark.Area, mark.Effect == MaskEffect.Pixelate ? ImageSampling.Nearest : ImageSampling.Linear);
                }
            }
        }
        dc.Restore();
    }

    // Downsample to block averages. A single sample misses dark glyphs on light backgrounds.
    readonly Dictionary<Mark, Bitmap> masks = new(ReferenceEqualityComparer.Instance);
    public void Dispose()
    {
        foreach (var grid in masks.Values) grid.Dispose();
        masks.Clear();
    }

    Bitmap PixelGrid(Rect area, int step)
    {
        int width = (int)area.Width, height = (int)area.Height;
        int cols = (width + step - 1) / step, rows = (height + step - 1) / step;
        var grid = new Bitmap(new(cols, rows), source.Format);
        for (int y = 0; y < rows; y++)
        {
            var dest = grid.GetRow(y);
            int top = (int)area.Y + y * height / rows, bottom = (int)area.Y + (y + 1) * height / rows;
            for (int x = 0; x < cols; x++)
            {
                int left = (int)area.X + x * width / cols, right = (int)area.X + (x + 1) * width / cols;
                long r = 0, g = 0, b = 0;
                for (int j = top; j < bottom; j++)
                {
                    var src = source.GetRow(j);
                    for (int i = left * 4; i < right * 4; i += 4)
                    {
                        r += src[i]; g += src[i + 1]; b += src[i + 2];
                    }
                }
                int n = (right - left) * (bottom - top);
                dest[4*x] = (byte)(r / n);
                dest[4*x+1] = (byte)(g / n);
                dest[4*x+2] = (byte)(b / n);
                dest[4*x+3] = 255;
            }
        }
        return grid;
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

    sealed record Mark(Tool Kind, Color Ink, int Thickness, float Scale, Point Origin, Point End)
    {
        // Pen vertices stay relative to the first point so moves share the original path.
        readonly List<Point> vertices = [Point.Zero];
        public MaskEffect Effect { get; init; }
        public string? Text { get; init; }
        public TextEngine? Engine { get; init; }
        public float Wrap { get; init; }
        TextLayout Layout => Engine!.CreateLayout(Text!, new ParagraphStyle
        {
            TextStyle = new TextStyle { FontSize = (14 + 2 * Thickness) / Scale, Foreground = new SolidColorBrush(Ink) }
        }, Wrap);

        public Rect Area
        {
            get
            {
                if (Text != null)
                {
                    var layout = Layout;
                    return new(Origin.X, Origin.Y, layout.Width, layout.Height);
                }
                if (Kind != Tool.Pen) return Bounds(Origin, End);
                return Rect.FromLTRB(Origin.X + vertices.Min(v => v.X), Origin.Y + vertices.Min(v => v.Y),
                    Origin.X + vertices.Max(v => v.X), Origin.Y + vertices.Max(v => v.Y));
            }
        }
        public bool Hit(Point p, float tolerance)
        {
            float limit = tolerance + Thickness / Scale / 2;
            var box = Area;
            if (!box.Inflate(limit).Contains(p)) return false;
            if (Kind is Tool.Mosaic or Tool.Text) return true;
            if (Kind == Tool.Rectangle) return box.Width <= 2 * limit || box.Height <= 2 * limit || !box.Inflate(-limit).Contains(p);
            if (Kind == Tool.Ellipse)
            {
                var v = p - box.Center;
                return Math.Abs(new Point(v.X / box.Width, v.Y / box.Height).Length - .5f) * Math.Min(box.Width, box.Height) <= limit;
            }
            bool Near(Point a, Point b)
            {
                var d = b - a;
                var v = p - a;
                float t = d.Length == 0 ? 0 : Math.Clamp((v.X*d.X + v.Y*d.Y)/(d.Length*d.Length), 0, 1);
                return (v - d * t).Length <= limit;
            }
            if (Kind == Tool.Arrow) return Near(Origin, End);
            for (int i = 1; i < vertices.Count; i++)
                if (Near(Origin + vertices[i-1], Origin + vertices[i])) return true;
            return (p - Origin).Length <= limit;
        }
        public bool Empty => Kind != Tool.Pen && (End == Origin || (Kind != Tool.Arrow && Bounds(Origin, End).IsEmpty));
        public Mark Extend(Point p)
        {
            if (Kind == Tool.Pen && p != End) vertices.Add(p - Origin);
            return this with { End = p };
        }

        public void Draw(DrawingContext dc)
        {
            float width = Thickness / Scale;
            var ink = Ink;
            var origin = Origin;
            var end = End;
            var stroke = new Stroke(width, StrokeCap.Round, StrokeJoin.Round);
            var box = Bounds(origin, end);
            switch (Kind)
            {
                case Tool.Text: Layout.Paint(dc, origin); break;
                case Tool.Rectangle: dc.StrokeRect(box, ink, stroke); break;
                case Tool.Ellipse: dc.StrokePath(VectorPath.FromEllipse(box), ink, stroke); break;
                case Tool.Pen:
                    dc.FillCircle(origin, width / 2, ink);
                    var pen = new PathBuilder().MoveTo(origin);
                    for (int i = 1; i < vertices.Count; i++) pen.LineTo(origin + vertices[i]);
                    dc.StrokePath(pen.ToPath(), ink, stroke);
                    break;
                case Tool.Arrow when origin != end:
                    var d = end - origin;
                    var v = d * Math.Min(.5f, 5 * width / d.Length);
                    var normal = new Point(-v.Y, v.X) * .45f;
                    dc.DrawLine(origin, end - v * .7f, ink, stroke);
                    dc.FillPath(new PathBuilder().MoveTo(end).LineTo(end - v + normal).LineTo(end - v - normal).Close().ToPath(), ink);
                    break;
            }
        }
    }
}
