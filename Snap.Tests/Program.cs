using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using Snap;

static void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine($"PASS  {name}");
}

using var source = new Bitmap(new PixelSize(200, 120));
for (int y = 0; y < source.Height; y++)
{
    var row = source.GetRow(y);
    for (int x = 0; x < source.Width; x++)
    {
        row[x * 4] = (byte)x;
        row[x * 4 + 1] = (byte)y;
        row[x * 4 + 2] = 50;
        row[x * 4 + 3] = 255;
    }
}
var doc = new Document(source);
void Drag(Point a, Point b)
{
    doc.Begin(a, 1);
    doc.Update(b);
    doc.End(b);
}
Drag(new(150, 80), new(20, 10));
Check(doc.Selection == new Rect(20, 10, 130, 70), "reverse selection");
using (var cropped = doc.Export())
using (var png = PngCodec.Decode(PngCodec.Encode(cropped)))
{
    Check(png.Width == 130 && png.Height == 70, "PNG dimensions");
    Check(png.GetPixel(0, 0) == source.GetPixel(20, 10) && png.GetPixel(129, 69) == source.GetPixel(149, 79), "pixel-accurate crop");
}
Drag(new(80, 40), new(199, 119));
Check(doc.Selection == new Rect(70, 50, 130, 70), "move constrained to screen");
Drag(new(70, 50), new(10, 20));
Check(doc.Selection == new Rect(10, 20, 190, 100), "resize corner");
Drag(new(105, 20), new(170, 30));
Check(doc.Selection == new Rect(10, 30, 190, 90), "resize edge");
doc.SelectAll();
foreach (var tool in new[] { Tool.Pen, Tool.Rectangle, Tool.Ellipse, Tool.Arrow, Tool.Mosaic })
{
    doc.Tool = tool;
    Drag(new(24, 21), new(102, 81));
    using var output = doc.Export();
    Check(!output.GetRow(51).SequenceEqual(source.GetRow(51)), $"draw {tool}");
    doc.Undo();
    using var restored = doc.Export();
    Check(!doc.CanUndo && restored.GetRow(51).SequenceEqual(source.GetRow(51)), $"undo {tool}");
}
doc.Reset();
Check(doc.Selection.IsEmpty && !doc.Dragging && doc.Tool == Tool.Move, "reset");
doc.SelectAll();
doc.Tool = Tool.Pen;
doc.Begin(new(50, 50), 1);
doc.Update(new(110, 110));
doc.CancelDrag();
Check(!doc.Dragging && !doc.CanUndo, "pointer cancellation discards draft");
