using AwAUI;
using AwAUI.Graphics;
using AwAUI.Imaging;
using AwAUI.Platform;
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
using var doc = new Document(source);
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
    doc.Choose(tool);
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
doc.Choose(Tool.Pen);
doc.Begin(new(50, 50), 1);
doc.Update(new(110, 110));
doc.CancelDrag();
Check(!doc.Dragging && !doc.CanUndo, "pointer cancellation discards draft");

doc.Choose(Tool.Rectangle);
Drag(new(20, 20), new(80, 60));
doc.Choose(Tool.Move);
Drag(new(20, 40), new(40, 50));
Check(doc.Highlight == new Rect(40, 30, 60, 40), "select and translate existing annotation");
Drag(new(100, 70), new(130, 90));
Check(doc.Highlight == new Rect(40, 30, 90, 60), "reshape selected annotation");
doc.Undo();
Check(doc.SelectMark(new(40, 40), 1) && doc.Highlight == new Rect(40, 30, 60, 40), "undo reshaping");
doc.Style(Color.Black, 8);
using (var output = doc.Export()) Check(output.GetPixel(40, 45) == Color.Black, "restyle selected annotation");
doc.Delete();
Check(!doc.HasMarks, "delete selected annotation");
doc.Undo();
Check(doc.HasMarks && doc.SelectMark(new(40, 40), 1) && doc.Thickness == 8, "undo deletion");
doc.Undo();
doc.Undo();
Check(doc.SelectMark(new(20, 40), 1) && doc.Thickness == 3, "undo style and translation");
doc.Undo();
Check(!doc.HasMarks, "undo creation");

foreach (var active in Enum.GetValues<Tool>())
{
    doc.Choose(Tool.Rectangle);
    Drag(new(25, 30), new(75, 60));
    doc.Choose(active);
    Drag(new(50, 30), new(53, 32));
    Check(doc.Tool == active && doc.Highlight == new Rect(28, 32, 50, 30), $"select while using {active}");
    doc.Nudge(1, 10);
    Check(doc.Highlight == new Rect(29, 42, 50, 30), $"nudge while using {active}");
    doc.Delete();
}
doc.Choose(Tool.Pen);
Drag(new(20, 20), new(70, 20));
doc.Begin(new(30, 20), 1, forceDraw: true);
doc.End(new(30, 90));
doc.Undo();
Check(doc.HasMarks && doc.SelectMark(new(50, 20), 1), "force drawing over an existing object");

using var white = new Bitmap(new PixelSize(100, 100));
for (int y = 0; y < 100; y++)
{
    var row = white.GetRow(y);
    row.Fill(255);
    if (y is >= 14 and < 20)
        for (int x = 13; x < 22; x++) row.Slice(4*x, 3).Clear();
}
using var mask = new Document(white);
mask.SelectAll();
mask.Choose(Tool.Mosaic);
mask.Begin(new(10, 10), 1);
mask.End(new(58, 58));
using var pixel = mask.Export();
Check(pixel.GetPixel(11, 11).R is > .45f and < .75f && pixel.GetPixel(21, 21) == pixel.GetPixel(11, 11),
    "white-background mosaic uses all pixels including dark text");
Check(pixel.GetPixel(9, 20) == Color.White && pixel.GetPixel(22, 10) == Color.White, "mask boundaries");
mask.Choose(Tool.Text);
Check(mask.SelectMark(new(25, 25), 1) && mask.MaskActive, "select mosaic from text tool");
mask.SetEffect(MaskEffect.Blur);
using var blur = mask.Export();
Check(!blur.GetRow(16).SequenceEqual(pixel.GetRow(16)), "blur smooths the pixelated grid");
mask.SetEffect(MaskEffect.Solid);
using var solid = mask.Export();
Check(solid.GetPixel(20, 20) == Color.Black && solid.GetPixel(58, 58) == Color.White, "solid mask");
mask.Undo();
using var restoredMask = mask.Export();
Check(restoredMask.GetRow(16).SequenceEqual(blur.GetRow(16)), "undo mask effect");

Check(Preferences.Record(PhysicalKey.ControlLeft, KeyModifiers.Control) == null, "recorder waits for a main key");
Check(Preferences.Record(PhysicalKey.Digit5, KeyModifiers.Alt | KeyModifiers.Control) == "Ctrl+Alt+5", "record number combination");
Check(Preferences.Record(PhysicalKey.F8, KeyModifiers.Shift | KeyModifiers.Control) == "Ctrl+Shift+F8", "record function combination");

var prefs = new Preferences { DirectoryName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()) };
Check(prefs.Name(new(2026, 12, 23, 13, 12, 11, 321)) == "AwAScreenshot-20261223-131211-321.png", "filename placeholders");
try
{
    var configPath = Path.Combine(prefs.DirectoryName, "settings.txt");
    prefs.WriteTo(configPath);
    var changed = prefs with { Silent = false, CloseToTray = false, Shortcut = "Ctrl+Shift+F8" };
    changed.WriteTo(configPath);
    Check(Preferences.ReadFrom(configPath) == changed, "settings persist immediately");
    try { (changed with { Pattern = "bad/name" }).WriteTo(configPath); throw new Exception("invalid update"); }
    catch (ArgumentException) { Check(Preferences.ReadFrom(configPath) == changed, "invalid edit keeps previous settings"); }
    try { changed.WriteTo(prefs.DirectoryName); throw new Exception("directory overwrite"); }
    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Check(Preferences.ReadFrom(configPath) == changed, "failed write leaves previous file readable"); }
    prefs.Save("test.png", [1]);
    var second = prefs.Save("test.png", [2]);
    Check(second == "test (1).png" && File.ReadAllBytes(Path.Combine(prefs.DirectoryName, "test.png"))[0] == 1, "no overwrite on collision");
}
finally
{
    File.Delete(Path.Combine(prefs.DirectoryName, "settings.txt"));
    File.Delete(Path.Combine(prefs.DirectoryName, "test.png"));
    File.Delete(Path.Combine(prefs.DirectoryName, "test (1).png"));
    Directory.Delete(prefs.DirectoryName);
}
foreach (var invalid in new[] { "../file", "NUL", "file?", "{unknown}" })
{
    try { (prefs with { Pattern = invalid }).Name(DateTime.Now); throw new Exception("accepted invalid filename"); }
    catch (ArgumentException) { Check(true, "reject " + invalid); }
}
Check((prefs with { Shortcut = "Ctrl+Alt+A" }).Gesture() == (prefs with { Shortcut = "alt + ctrl + a" }).Gesture(), "hotkey equivalence");
foreach (var invalid in new[] { "Ctrl+Ctrl+A", "A", "Alt+", "F12", "Ctrl+12" })
{
    try { (prefs with { Shortcut = invalid }).Gesture(); throw new Exception("accepted invalid key"); }
    catch (ArgumentException) { Check(true, "reject shortcut " + invalid); }
}
Check(Releases.Newer("v1.0.0-beta.10", "1.0.0-beta.2") && Releases.Newer("v1.0.0", "1.0.0-beta.2") &&
    !Releases.Newer("v1.1.0-beta.1", "1.0.0") && !Releases.Newer("v1.0.0", "1.0.0"), "release channels and ordering");

using var next = new Bitmap(new PixelSize(200, 120));
for (int y = 0; y < 120; y++)
{
    source.GetRow(y).CopyTo(next.GetRow(y));
    for (int x = 0; x < 200; x++)
        next.GetRow(y)[x * 4 + 1] = (byte)(y + 41);
}
Check(Scrolling.Offset(source, source) == 0, "scroll end");
Check(Scrolling.Offset(source, next) == 41, "vertical overlap");
using var combined = Scrolling.Append(source, next, 41);
Check(combined.Height == 161 && combined.GetPixel(10, 120) == next.GetPixel(10, 79) &&
    combined.GetPixel(10, 160) == next.GetPixel(10, 119), "seam and final row");
Check(Scrolling.Offset(next, source) < 0, "reject reverse scroll");
var releaseIndex = Array.IndexOf(args, "--releases");
if (releaseIndex >= 0)
{
    var current = args.ElementAtOrDefault(releaseIndex + 1) ?? "0.0.0-beta.0";
    Console.WriteLine($"Update for {current}: {await Releases.Latest(current) ?? "none"}");
}

Check(DesktopSession.StartHidden(false, true, false, false, false), "explicit tray startup");
Check(!DesktopSession.StartHidden(true, true, true, true, false), "show overrides tray and silent");
Check(!DesktopSession.StartHidden(false, false, true, false, false), "first interactive launch stays visible");
Check(DesktopSession.StartHidden(false, false, true, true, false), "configured silent startup");
Check(!DesktopSession.StartHidden(false, true, true, true, true), "startup error remains visible");
if (!OperatingSystem.IsWindows())
{
    var sandbox = Directory.CreateTempSubdirectory();
    try
    {
        var home = sandbox.FullName;
        var mac = LoginItem.Location(true, home, null);
        var linux = LoginItem.Location(false, home, "relative");
        Check(linux == Path.Combine(home, ".config/autostart/awa-screenshot.desktop") &&
            LoginItem.Location(false, home, home) == Path.Combine(home, "autostart/awa-screenshot.desktop"), "XDG config resolution");
        var exe = "/Applications/Test & <1>/AwAScreenshot";
        var plist = LoginItem.Entry(true, exe);
        var argsList = System.Xml.Linq.XDocument.Parse(plist).Descendants("array").Single().Elements().Select(n => n.Value);
        Check(argsList.SequenceEqual([exe, "--tray"]), "LaunchAgent argument escaping");
        var desktop = LoginItem.Entry(false, "/tmp/My $App%f");
        Check(desktop.Contains("Exec=\"/tmp/My \\\\$App%%f\" --tray"), "XDG argument escaping");
        foreach (var path in new[] { mac, linux })
        {
            var entry = path == mac ? plist : desktop;
            LoginItem.Commit(path, true, entry, () => { });
            Check(File.ReadAllText(path) == entry, "install login entry");
            try { LoginItem.Commit(path, false, "", () => throw new IOException()); }
            catch (IOException) { }
            Check(File.ReadAllText(path) == entry, "restore login entry on settings failure");
            LoginItem.Commit(path, false, "", () => { });
            Check(!File.Exists(path), "disable login entry");
        }
    }
    finally { sandbox.Delete(true); }
}

var work = new Rect(0, 32, 1440, 800);
var region = new Rect(100, 165, 1240, 600);
var controls = ScrollStrip.Place(work, region);
Check(controls is { } strip && strip.Intersect(work) == strip && !strip.Intersects(region.Inflate(24)), "progress controls stay outside captured region");
Check(ScrollStrip.Place(work, work) == null, "no progress overlay inside fullscreen crop");
Check(ScrollStrip.Place(work, new Rect(0, 0, 950, 900)) is { X: > 950 }, "progress controls can use side space");
var window = LongPreview.WindowBounds(work);
Check(window.Intersect(work) == window && window.Width < work.Width && window.Height < work.Height, "windowed preview within work area");
var preview = new LongPreview();
var box = new Rect(0, 0, 960, 720);
var top = preview.Layout(box, 1840, 12000);
Check(top.Width == preview.Viewport.Width && top.Top == preview.Viewport.Top && top.Height > box.Height, "long image starts at top fit to width");
Check(preview.Viewport.Bottom < box.Bottom - 62 && preview.Toggle.Bottom < preview.Viewport.Top, "preview reserves header and fixed toolbar space");
preview.Scroll(20000);
var bottom = preview.Layout(box, 1840, 12000);
Check(bottom.Bottom == preview.Viewport.Bottom && Math.Abs(preview.Thumb.Bottom - preview.Track.Bottom) < .01f, "scroll clamped to final pixel");
preview.ToggleFit();
var overview = preview.Layout(box, 1840, 12000);
Check(overview.Height <= preview.Viewport.Height + .01f && preview.Track.IsEmpty, "overview shows whole image without scroll bar");
preview.ToggleFit();
Check(preview.Layout(box, 1840, 12000) == bottom, "return to same editing position");
preview.Begin(preview.Thumb.Center.Y);
preview.Drag(0);
preview.End();
Check(preview.Offset == 0 && !preview.Dragging, "drag thumb to top");
